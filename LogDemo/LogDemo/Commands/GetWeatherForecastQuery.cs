using MediatR;

namespace LogDemo.Commands;

public class GetWeatherForecastQuery : IRequest<GetWeatherForecastQueryResponse>;

public class GetWeatherForecastQueryResponse
{
    public IReadOnlyCollection<WeatherForecast> WeatherForecasts { get; set; }
}

/// <summary>
/// Я добавил комментарий и исправил баг
/// </summary>
internal sealed class GetWeatherForecastQueryHandler : IRequestHandler<GetWeatherForecastQuery, GetWeatherForecastQueryResponse>
{
    private readonly ILogger<GetWeatherForecastQueryHandler> _logger;

    public GetWeatherForecastQueryHandler(ILogger<GetWeatherForecastQueryHandler> logger)
    {
        _logger = logger;
    }

    private static readonly string[] Summaries =
    [
        "Freezing", "Bracing", "Chilly", "Cool", "Mild", "Warm", "Balmy", "Hot", "Sweltering", "Scorching"
    ];

    public Task<GetWeatherForecastQueryResponse> Handle(GetWeatherForecastQuery request, CancellationToken cancellationToken)
    {
        var response = new GetWeatherForecastQueryResponse()
        {
            WeatherForecasts = Enumerable.Range(1, 5).Select(index => new WeatherForecast
                {
                    Date = DateOnly.FromDateTime(DateTime.Now.AddDays(index)),
                    TemperatureC = Random.Shared.Next(-20, 55),
                    Summary = Summaries[Random.Shared.Next(Summaries.Length)]
                })
                .ToArray()
        };

        _logger.LogInformation(EventsIds.WeatherForecastCreated, "");

        return Task.FromResult(response);
    }
}