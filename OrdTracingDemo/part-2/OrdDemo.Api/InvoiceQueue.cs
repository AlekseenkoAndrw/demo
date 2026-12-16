using System.Collections.Concurrent;
using System.Diagnostics;
using System.Threading.Channels;

namespace OrdDemo.Api;

/// <summary>
/// Вместе с актом передаём обработчику контекст шага invoice.enqueue.
/// Очередь и обработчик работают в одном процессе, поэтому сериализация не нужна.
/// </summary>
/// <param name="Id">Номер попытки отправить акт. API возвращает его в поле operationId.</param>
/// <param name="Request">Акт из запроса клиента.</param>
/// <param name="Context">TraceId, SpanId и другие данные текущей операции на момент постановки в очередь.</param>
/// <param name="Linked">При true обработчик начнёт новую трассировку со ссылкой на исходную.</param>
public sealed record InvoiceJob(
    Guid Id,
    RegisterInvoiceRequest Request,
    ActivityContext Context,
    bool Linked);

/// <summary>
/// По этим данным клиент узнаёт, дошёл ли акт до шлюза и где искать вызов в Jaeger.
/// </summary>
/// <param name="OperationId">Номер операции из ответа на POST.</param>
/// <param name="Status">Текущий этап обработки или результат отправки.</param>
/// <param name="WorkerTraceId">Идентификатор трассировки обработчика, если он доступен.</param>
public sealed record InvoiceStatus(
    Guid OperationId,
    string Status,
    string? WorkerTraceId = null);

/// <summary>
/// В очереди могут ждать до 32 актов. При перезапуске API мы теряем и задания, и их статусы.
/// </summary>
public sealed class InvoiceQueue
{
    private readonly Channel<InvoiceJob> _channel = Channel.CreateBounded<InvoiceJob>(
        new BoundedChannelOptions(32)
        {
            SingleReader = true,
            FullMode = BoundedChannelFullMode.Wait
        });

    private readonly ConcurrentDictionary<Guid, InvoiceStatus> _statuses = new();

    /// <summary>
    /// Если места нет, сразу возвращает false, чтобы API мог ответить клиенту кодом 503.
    /// </summary>
    public bool TryEnqueue(InvoiceJob job)
    {
        // Обработчик может забрать акт сразу после TryWrite.
        // Если записать queued позже, мы рискуем заменить им статус processing.
        _statuses[job.Id] = new(job.Id, "queued");

        if (_channel.Writer.TryWrite(job))
        {
            return true;
        }

        _statuses.TryRemove(job.Id, out _);
        return false;
    }

    /// <summary>
    /// Когда очередь пуста, обработчик ждёт здесь следующий акт.
    /// </summary>
    public IAsyncEnumerable<InvoiceJob> ReadAllAsync(CancellationToken ct) => _channel.Reader.ReadAllAsync(ct);

    /// <summary>
    /// Возвращает статус отправки по operationId или null, если такой операции нет.
    /// </summary>
    public InvoiceStatus? Find(Guid id) => _statuses.GetValueOrDefault(id);

    /// <summary>
    /// Сохраняет статус, который клиент увидит при следующем запросе к API.
    /// </summary>
    public void Set(InvoiceStatus status) => _statuses[status.OperationId] = status;
}