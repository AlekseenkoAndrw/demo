using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Erir.Mock.Api.Controllers;

/// <summary>
/// Имитирует ответ шлюза ЕРИР. Данные остаются на стенде.
/// </summary>
[ApiController]
[Route("internal/submissions")]
[Consumes("application/json")]
[Tags("Erir.Mock.Api")]
public sealed class SubmissionsController : ControllerBase
{
    /// <summary>Принять данные в учебном шлюзе</summary>
    /// <remarks>
    /// Обычно шлюз ждёт 90 мс и отвечает `202`. При `slow=true` задержка вырастет до 1,8 секунды.
    /// С `fail=true` шлюз подождёт столько же и вернёт `503`. Оба флага можно включить вместе.
    /// Чтобы увидеть весь путь акта в Jaeger, начните с запроса к API ОРД.
    /// </remarks>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(void), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(void), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Submit(
        [FromBody, Required] GatewaySubmission request,
        CancellationToken cancellationToken)
    {
        using var activity = MockTelemetry.Source.StartActivity("erir.mock.process");

        // В Jaeger длительность erir.mock.process покажет, сколько времени акт провёл в самом шлюзе.
        await Task.Delay(request.Slow ? 1800 : 90, cancellationToken);

        if (request.Fail)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        return Accepted(new
        {
            receiptId = Guid.NewGuid(),
            status = "accepted"
        });
    }
}