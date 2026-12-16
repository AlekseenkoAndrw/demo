using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace OrdDemo.Api.Controllers;

/// <summary>
/// При прямой отправке API ждёт ответа учебного шлюза. Очередь в этих запросах не участвует.
/// </summary>
[ApiController]
[Route("api")]
[Consumes("application/json")]
[Tags("OrdDemo.Api")]
[ProducesResponseType(StatusCodes.Status202Accepted)]
[ProducesResponseType(typeof(void), StatusCodes.Status400BadRequest)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway, "application/problem+json")]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status504GatewayTimeout, "application/problem+json")]
public sealed class DocumentsController(OrdRegistrationService service) : ControllerBase
{
    /// <summary>Передать креатив</summary>
    /// <remarks>
    /// Укажите `creativeId` и `contractId`. Когда шлюз примет креатив, API вернёт `202`.
    /// По `traceId` из ответа откройте трассировку в Jaeger и найдите шаг `creative.register`.
    /// </remarks>
    [HttpPost("creatives")]
    public Task<IActionResult> SubmitCreative(
        [FromBody, Required] RegisterCreativeRequest request,
        CancellationToken cancellationToken)
    {
        var command = new OrdCommand(
            OrdEntityType.Creative,
            request.CreativeId,
            ContractId: request.ContractId,
            Slow: request.Slow,
            Fail: request.Fail);

        return SubmitAsync(command, cancellationToken);
    }

    /// <summary>Передать акт и дождаться ответа шлюза</summary>
    /// <remarks>
    /// Укажите номер акта и сумму больше нуля. Здесь `202` со статусом `submitted_to_gateway`
    /// означает, что учебный шлюз уже принял акт.
    ///
    /// С `slow=true` вы увидите, как задержка в шлюзе влияет на время ответа API.
    /// С `fail=true` шлюз вернёт `503`, а API ответит `502`. По `traceId` из ответа
    /// откройте Jaeger и сравните коды двух HTTP-запросов.
    ///
    /// Чтобы получить ответ сразу после постановки акта в очередь, выберите `POST /api/invoices/background`.
    /// </remarks>
    [HttpPost("invoices")]
    public Task<IActionResult> SubmitInvoice(
        [FromBody, Required] RegisterInvoiceRequest request,
        CancellationToken cancellationToken)
    {
        var command = new OrdCommand(
            OrdEntityType.Invoice,
            request.InvoiceId,
            ContractId: request.ContractId,
            Amount: request.Amount,
            Slow: request.Slow,
            Fail: request.Fail);

        return SubmitAsync(command, cancellationToken);
    }

    /// <summary>Передать статистику показов</summary>
    /// <remarks>
    /// Укажите, к какому креативу и акту относятся показы. При `impressions=0` API отправит
    /// статистику в шлюз. При отрицательном значении вернёт `400` ещё до вызова шлюза.
    /// В Jaeger ищите шаг `statistics.submit`.
    /// </remarks>
    [HttpPost("statistics")]
    public Task<IActionResult> SubmitStatistics(
        [FromBody, Required] SubmitStatisticsRequest request,
        CancellationToken cancellationToken)
    {
        var command = new OrdCommand(
            OrdEntityType.Statistics,
            request.StatisticsId,
            CreativeId: request.CreativeId,
            InvoiceId: request.InvoiceId,
            Impressions: request.Impressions,
            Slow: request.Slow,
            Fail: request.Fail);

        return SubmitAsync(command, cancellationToken);
    }

    private async Task<IActionResult> SubmitAsync(OrdCommand command, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(command.EntityId) ||
            command.EntityType == OrdEntityType.Invoice && (command.Amount is null or <= 0) ||
            command.EntityType == OrdEntityType.Statistics && (command.Impressions is null or < 0))
        {
            return BadRequest(new
            {
                error = "invalid_data"
            });
        }

        try
        {
            var operationId = await service.SubmitAsync(command, cancellationToken);

            return Accepted(new
            {
                operationId,
                status = "submitted_to_gateway",
                traceId = Activity.Current?.TraceId.ToString()
            });
        }
        catch (HttpRequestException)
        {
            return GatewayProblem(StatusCodes.Status502BadGateway, "Ошибка передачи данных во внешний сервис");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return GatewayProblem(StatusCodes.Status504GatewayTimeout, "Превышено время ожидания внешнего сервиса");
        }
    }

    private JsonResult GatewayProblem(int statusCode, string title)
    {
        var problem = ProblemDetailsFactory.CreateProblemDetails(HttpContext, statusCode: statusCode, title: title);

        // Для ответа 502 берём TraceId из Activity. Это значение можно сразу вставить в поиск Jaeger.
        if (statusCode == StatusCodes.Status502BadGateway)
        {
            problem.Extensions["traceId"] = Activity.Current?.TraceId.ToString();
        }
        else
        {
            problem.Extensions.Remove("traceId");
        }

        return new JsonResult(problem)
        {
            StatusCode = statusCode,
            ContentType = "application/problem+json"
        };
    }
}