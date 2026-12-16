using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace OrdDemo.Api.Controllers;

/// <summary>
/// Принимает акт в очередь и по номеру операции показывает, чем закончилась отправка.
/// </summary>
[ApiController]
[Route("api/invoices/background")]
[Tags("OrdDemo.Api")]
public sealed class InvoiceQueueController(InvoiceQueue queue, ILogger<InvoiceQueue> logger) : ControllerBase
{
    /// <summary>Добавить акт в очередь для фоновой передачи</summary>
    /// <remarks>
    /// Ответ `202` со статусом `queued` означает, что API положил акт в очередь.
    /// Шлюз ещё может вернуть ошибку. Чтобы узнать результат, скопируйте `operationId`
    /// из ответа и подставьте его в `GET /api/invoices/background/{id}`.
    ///
    /// Начните с `linked=false`. Вставьте `traceId` из ответа на POST в поле Lookup by Trace ID в Jaeger.
    /// При стандартных настройках стенда вы увидите приём акта и вызов шлюза в одной трассировке.
    ///
    /// Повторите отправку с `linked=true`. Теперь откройте в Jaeger `workerTraceId` из ответа на GET.
    /// В разделе Links у шага `invoice.consume` вы найдёте ссылку на исходную трассировку.
    ///
    /// Если очередь заполнена, API вернёт `503` и акт в очередь не попадёт.
    /// </remarks>
    /// <param name="request">Для примера укажите номер акта ACT-2048 и сумму больше нуля.</param>
    /// <param name="linked">
    /// Выберите `false` для общей трассировки (по умолчанию) или `true` для отдельной трассировки обработчика.
    /// </param>
    [HttpPost]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(void), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(void), StatusCodes.Status503ServiceUnavailable)]
    public IActionResult Enqueue(
        [FromBody, Required] RegisterInvoiceRequest request,
        [FromQuery] bool? linked)
    {
        if (Request.Query.TryGetValue(nameof(linked), out var values) && (values.Count != 1 || linked is null))
        {
            return BadRequest();
        }

        if (string.IsNullOrWhiteSpace(request.InvoiceId) || request.Amount <= 0)
        {
            return BadRequest(new
            {
                error = "invalid_data"
            });
        }

        var operationId = Guid.NewGuid();

        using var activity = OrdTelemetry.Source.StartActivity("invoice.enqueue", ActivityKind.Producer);
        activity?.SetTag("app.ord.operation.id", operationId.ToString());

        // Сейчас активна invoice.enqueue. Геттер Context читает у неё TraceId и SpanId.
        // В очередь кладём копию контекста, которая останется у обработчика после завершения запроса.
        var context = Activity.Current?.Context ?? default;
        var job = new InvoiceJob(operationId, request, context, linked ?? false);

        if (!queue.TryEnqueue(job))
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        // По InvoiceId найдём в Discover все попытки отправить акт, по OperationId выберем одну.
        using var logScope = logger.BeginScope(new Dictionary<string, object>
        {
            ["OperationId"] = operationId,
            ["InvoiceId"] = request.InvoiceId
        });

        logger.LogInformation("Акт принят в очередь");

        return Accepted(
            $"/api/invoices/background/{operationId}",
            new
            {
                operationId,
                status = "queued",
                traceId = context.TraceId.ToString()
            });
    }

    /// <summary>Узнать результат фоновой передачи акта</summary>
    /// <remarks>
    /// Один и тот же акт можно отправить несколько раз. У каждой попытки свой `operationId`.
    ///
    /// Ответ `200` подтверждает, что API нашёл операцию. О том, что произошло с актом, расскажет поле `status`.
    ///
    /// Пока акт ждёт в очереди, его статус будет `queued`. Как только обработчик заберёт акт,
    /// вы увидите `processing`.
    ///
    /// Если шлюз принял акт, статус сменится на `submitted_to_gateway`. Если отправка завершилась
    /// с ошибкой, вы увидите `failed`. Статус `cancelled` означает, что остановка приложения
    /// прервала отправку.
    ///
    /// Чтобы увидеть вызов шлюза в Jaeger, скопируйте `workerTraceId`, если он уже появился.
    /// После перезапуска API история операций теряется, и по старому номеру вы получите `404`.
    /// </remarks>
    /// <param name="id">Вставьте `operationId` из ответа на `POST /api/invoices/background`.</param>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(InvoiceStatus), StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType(typeof(void), StatusCodes.Status404NotFound)]
    public IActionResult GetStatus([FromRoute] Guid id)
    {
        var status = queue.Find(id);
        return status is null ? NotFound() : Ok(status);
    }
}