using System.Collections.Concurrent;

namespace OrdDemo.Api;

/// <summary>
/// Хранит документы и состояние их передачи в памяти до завершения процесса.
/// </summary>
public sealed class OrdRepository
{
    /// <summary>
    /// Документы по идентификатору операции; допускает обращения из параллельных запросов.
    /// </summary>
    private readonly ConcurrentDictionary<Guid, StoredDocument> _documents = new();

    /// <summary>
    /// Имитирует сохранение документа и создаёт запись со статусом created.
    /// </summary>
    /// <param name="operationId">Идентификатор операции, под которым документ хранится в памяти.</param>
    /// <param name="command">Данные передаваемой операции и параметры имитации задержки или ошибки.</param>
    /// <param name="cancellationToken">Сигнал отмены обработки запроса.</param>
    public async Task PersistAsync(
        Guid operationId,
        OrdCommand command,
        CancellationToken cancellationToken)
    {
        using var activity = OrdTelemetry.Source.StartActivity(
            "ord.document.persist");

        // Имитируем обращение к хранилищу.
        await Task.Delay(80, cancellationToken);

        _documents[operationId] = new StoredDocument(
            command.EntityType,
            command.EntityId,
            "created");

        activity?.SetTag("app.storage.type", "in-memory");
    }

    /// <summary>
    /// Устанавливает статус submitted после приёма данных шлюзом. Если запись отсутствует, ничего не меняет.
    /// </summary>
    /// <param name="operationId">Идентификатор операции, под которым документ хранится в памяти.</param>
    /// <param name="cancellationToken">Сигнал отмены обработки запроса.</param>
    public async Task MarkSubmittedAsync(
        Guid operationId,
        CancellationToken cancellationToken)
    {
        using var activity = OrdTelemetry.Source.StartActivity(
            "ord.operation.mark_submitted");

        await Task.Delay(10, cancellationToken);

        if (_documents.TryGetValue(operationId, out var document))
        {
            _documents[operationId] = document with { Status = "submitted" };
        }
    }

    /// <summary>
    /// Запись документа в учебном хранилище.
    /// </summary>
    /// <param name="EntityType">Тип передаваемых данных; определяет названия операций трассировки.</param>
    /// <param name="EntityId">Идентификатор креатива, акта или набора статистики, передаваемого в операции.</param>
    /// <param name="Status">Состояние передачи: created после сохранения или submitted после приёма шлюзом.</param>
    private sealed record StoredDocument(
        OrdEntityType EntityType,
        string EntityId,
        string Status);
}