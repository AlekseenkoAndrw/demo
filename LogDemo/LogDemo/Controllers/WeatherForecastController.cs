using LogDemo.Commands;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace LogDemo.Controllers;

[ApiController]
[Route("[controller]")]
public class WeatherForecastController : ControllerBase
{
    private readonly ILogger<WeatherForecastController> _logger;
    private IMediator _mediator;

    public WeatherForecastController(ILogger<WeatherForecastController> logger, IMediator mediator)
    {
        _logger = logger;
        _mediator = mediator;
    }

    [HttpGet(Name = "GetWeatherForecast")]
    public async Task<GetWeatherForecastQueryResponse> GetWeatherForecast()
    {
        using var loggingScope = _logger.BeginScope(new Dictionary<string, object>
        {
            ["Path"] = HttpContext.Request.Path
        });

        var response = await _mediator.Send(new GetWeatherForecastQuery());

        return response;
    }
}