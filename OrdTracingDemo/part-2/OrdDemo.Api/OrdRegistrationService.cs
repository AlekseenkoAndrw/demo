using System.Diagnostics;
using System.Net.Http.Json;

namespace OrdDemo.Api;

/// <summary>
/// И контроллер, и фоновый обработчик передают документ шлюзу через этот сервис.
/// В Jaeger можно отдельно сравнить время проверки, сохранения и вызова шлюза.
/// </summary>
/// <param name="client">Клиент учебного шлюза с тайм-аутом в пять секунд.</param>
/// <param name="repository">Хранилище документов в памяти API.</param>
public sealed class OrdRegistrationService(
    HttpClient client,
    OrdRepository repository)
{
    /// <summary>
    /// Сохраняет документ и отмечает его как отправленный только после успешного ответа шлюза.
    /// </summary>
    /// <param name="command">Документ и выбранный в Swagger сценарий ответа шлюза.</param>
    /// <param name="cancellationToken">Сигнал отмены HTTP-запроса или остановки обработчика.</param>
    /// <param name="existingOperationId">Номер, который клиент уже получил при постановке акта в очередь.</param>
    /// <returns>Номер отправки. При прямом вызове создаём его здесь.</returns>
    public async Task<Guid> SubmitAsync(
        OrdCommand command,
        CancellationToken cancellationToken,
        Guid? existingOperationId = null)
    {
        var operationName = GetOperationName(command.EntityType);

        // Если у обработчика нет текущей Activity, здесь может начаться новая трассировка.
        // Тогда первым шагом в Jaeger будет invoice.register, а приёма акта в ней не будет.
        using var activity = OrdTelemetry.Source.StartActivity(operationName, ActivityKind.Internal);
        activity.EnrichWithOrdData(command);

        var operationId = existingOperationId ?? Guid.NewGuid();
        activity?.SetTag("app.ord.operation.id", operationId.ToString());

        try
        {
            await ValidateAsync(command, cancellationToken);
            await repository.PersistAsync(operationId, command, cancellationToken);

            // Шлюз работает в другом процессе. HttpClient передаёт ему TraceId и SpanId
            // исходящего HTTP-вызова в заголовке traceparent.
            using var response = await client.PostAsJsonAsync(
                "/internal/submissions",
                new GatewaySubmission(operationName, command.EntityId, command.Slow, command.Fail),
                cancellationToken);

            response.EnsureSuccessStatusCode();

            await repository.MarkSubmittedAsync(operationId, cancellationToken);

            activity?.SetTag("app.ord.submission.status", "accepted_by_gateway");
            activity?.AddEvent(new ActivityEvent("submission.accepted"));

            return operationId;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            activity?.SetTag("error.type", exception.GetType().FullName);
            activity?.SetStatus(ActivityStatusCode.Error, "submission_failed");
            activity?.AddException(exception);

            throw;
        }
    }

    private static async Task ValidateAsync(OrdCommand command, CancellationToken cancellationToken)
    {
        var operationName = command.EntityType switch
        {
            OrdEntityType.Creative => "creative.validate",
            OrdEntityType.Invoice => "invoice.validate",
            OrdEntityType.Statistics => "statistics.validate",
            _ => "ord.validate"
        };

        using var activity = OrdTelemetry.Source.StartActivity(operationName);

        // Контроллер уже проверил поля запроса. Здесь имитируем проверку документа по бизнес-правилам.
        await Task.Delay(25, cancellationToken);
    }

    private static string GetOperationName(OrdEntityType entityType)
    {
        return entityType switch
        {
            OrdEntityType.Creative => "creative.register",
            OrdEntityType.Invoice => "invoice.register",
            OrdEntityType.Statistics => "statistics.submit",
            _ => "ord.process"
        };
    }
}