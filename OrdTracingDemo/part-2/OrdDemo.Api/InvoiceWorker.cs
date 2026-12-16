using System.Diagnostics;

namespace OrdDemo.Api;

/// <summary>
/// Забирает акты из очереди и передаёт их шлюзу, даже если клиент уже закрыл Swagger.
/// </summary>
public sealed class InvoiceWorker(
    InvoiceQueue queue,
    IServiceScopeFactory scopes,
    ILogger<InvoiceWorker> logger) : BackgroundService
{
    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var job in queue.ReadAllAsync(stoppingToken))
        {
            // Этот цикл работает независимо от HTTP-запроса. Контекст берём из задания.
            // При linked=false у invoice.consume тот же TraceId, а в ParentSpanId попадёт SpanId шага invoice.enqueue.
            // При linked=true начинаем новую трассировку. В Jaeger связь видна в разделе Links.
            using var activity = job.Linked
                ? OrdTelemetry.Source.StartActivity(
                    "invoice.consume",
                    ActivityKind.Consumer,
                    parentContext: default(ActivityContext),
                    links: job.Context.TraceId == default ? null : [new ActivityLink(job.Context)])
                : OrdTelemetry.Source.StartActivity("invoice.consume", ActivityKind.Consumer, job.Context);

            activity?.SetTag("app.ord.operation.id", job.Id.ToString());
            var traceId = activity?.TraceId.ToString();

            // Даже если семплер пропустил трассировку, по номеру акта в Discover найдём запись об ошибке.
            using var logScope = logger.BeginScope(new Dictionary<string, object>
            {
                ["OperationId"] = job.Id,
                ["InvoiceId"] = job.Request.InvoiceId
            });

            queue.Set(new(job.Id, "processing", traceId));

            try
            {
                logger.LogInformation("Начата фоновая передача акта");

                using var scope = scopes.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<OrdRegistrationService>();

                await service.SubmitAsync(
                    new OrdCommand(
                        OrdEntityType.Invoice,
                        job.Request.InvoiceId,
                        ContractId: job.Request.ContractId,
                        Amount: job.Request.Amount,
                        Slow: job.Request.Slow,
                        Fail: job.Request.Fail),
                    stoppingToken,
                    job.Id);

                queue.Set(new(job.Id, "submitted_to_gateway", traceId));
                logger.LogInformation("Акт принят учебным шлюзом");
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                queue.Set(new(job.Id, "cancelled", traceId));
                logger.LogInformation("Обработка прервана при остановке приложения");
                break;
            }
            catch (Exception exception)
            {
                // При tail sampling Collector сохранит трассировку с ошибкой, даже если шлюз ответил быстро.
                activity?.SetStatus(ActivityStatusCode.Error, "submission_failed");
                queue.Set(new(job.Id, "failed", traceId));
                logger.LogError(exception, "Не удалось передать акт");
            }
        }
    }
}