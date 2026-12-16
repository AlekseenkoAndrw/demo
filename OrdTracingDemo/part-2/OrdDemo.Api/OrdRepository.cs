using System.Collections.Concurrent;

namespace OrdDemo.Api;

/// <summary>
/// Храним документы в памяти до перезапуска API. У каждой попытки отправить акт своя запись.
/// </summary>
public sealed class OrdRepository
{
    private readonly ConcurrentDictionary<Guid, StoredDocument> _documents = new();

    /// <summary>
    /// Записывает документ до вызова шлюза. В Jaeger этому шагу соответствует ord.document.persist.
    /// </summary>
    public async Task PersistAsync(
        Guid operationId,
        OrdCommand command,
        CancellationToken cancellationToken)
    {
        using var activity = OrdTelemetry.Source.StartActivity("ord.document.persist");

        // Задержка в 80 мс имитирует запись документа в базу.
        await Task.Delay(80, cancellationToken);

        _documents[operationId] = new StoredDocument(command.EntityType, command.EntityId, "created");

        activity?.SetTag("app.storage.type", "in-memory");
    }

    /// <summary>
    /// Меняет статус документа с created на submitted. Если шлюз вернул 503,
    /// до этого шага мы не дойдём и в Jaeger его не увидим.
    /// </summary>
    public async Task MarkSubmittedAsync(Guid operationId, CancellationToken cancellationToken)
    {
        using var activity = OrdTelemetry.Source.StartActivity("ord.operation.mark_submitted");

        await Task.Delay(10, cancellationToken);

        if (_documents.TryGetValue(operationId, out var document))
        {
            _documents[operationId] = document with
            {
                Status = "submitted"
            };
        }
    }

    private sealed record StoredDocument(
        OrdEntityType EntityType,
        string EntityId,
        string Status);
}