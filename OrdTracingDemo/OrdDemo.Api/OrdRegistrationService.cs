using System.Diagnostics;
using System.Net.Http.Json;

namespace OrdDemo.Api;

/// <summary>
/// Выполняет учебную обработку, сохранение и передачу данных с трассировкой каждого этапа.
/// </summary>
/// <param name="client">HTTP-клиент с адресом учебного шлюза и ограничением времени ожидания.</param>
/// <param name="repository">Хранилище документов и состояния их передачи в памяти.</param>
public sealed class OrdRegistrationService(
    HttpClient client,
    OrdRepository repository)
{
    /// <summary>
    /// Передаёт документ шлюзу и отмечает его отправку. При сбое записывает исключение в трассировку и передаёт его вызывающему коду.
    /// </summary>
    /// <param name="command">Данные передаваемой операции и параметры имитации задержки или ошибки.</param>
    /// <param name="cancellationToken">Сигнал отмены обработки запроса.</param>
    /// <returns>Идентификатор операции, данные которой приняты учебным шлюзом.</returns>
    public async Task<Guid> SubmitAsync(
        OrdCommand command,
        CancellationToken cancellationToken)
    {
        var operationName = GetOperationName(command.EntityType);

        using var activity = OrdTelemetry.Source.StartActivity(
            operationName,
            ActivityKind.Internal);

        activity.EnrichWithOrdData(command);

        var operationId = Guid.NewGuid();

        try
        {
            await ValidateAsync(
                command,
                cancellationToken);

            await repository.PersistAsync(
                operationId,
                command,
                cancellationToken);

            using var response = await client.PostAsJsonAsync(
                "/internal/submissions",
                new GatewaySubmission(
                    operationName,
                    command.EntityId,
                    command.Slow,
                    command.Fail),
                cancellationToken);

            response.EnsureSuccessStatusCode();

            await repository.MarkSubmittedAsync(
                operationId,
                cancellationToken);

            activity?.SetTag(
                "app.ord.submission.status",
                "accepted_by_gateway");

            activity?.AddEvent(
                new ActivityEvent("submission.accepted"));

            return operationId;
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            activity?.SetTag(
                "error.type",
                exception.GetType().FullName);

            activity?.SetStatus(
                ActivityStatusCode.Error,
                "submission_failed");

            activity?.AddException(exception);

            throw;
        }
    }

    /// <summary>
    /// Имитирует проверку данных задержкой 25 мс и создаёт отдельную операцию трассировки. Бизнес-правила не проверяет.
    /// </summary>
    /// <param name="command">Данные передаваемой операции и параметры имитации задержки или ошибки.</param>
    /// <param name="cancellationToken">Сигнал отмены обработки запроса.</param>
    private static async Task ValidateAsync(
        OrdCommand command,
        CancellationToken cancellationToken)
    {
        var operationName = command.EntityType switch
        {
            OrdEntityType.Creative => "creative.validate",
            OrdEntityType.Invoice => "invoice.validate",
            OrdEntityType.Statistics => "statistics.validate",
            _ => "ord.validate"
        };

        using var activity = OrdTelemetry.Source.StartActivity(
            operationName);

        // Учебная имитация проверки данных.
        await Task.Delay(25, cancellationToken);
    }

    /// <summary>
    /// Выбирает постоянное название операции трассировки по типу данных.
    /// </summary>
    /// <param name="entityType">Тип передаваемых данных; определяет названия операций трассировки.</param>
    /// <returns>Название регистрации креатива, регистрации акта или передачи статистики.</returns>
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