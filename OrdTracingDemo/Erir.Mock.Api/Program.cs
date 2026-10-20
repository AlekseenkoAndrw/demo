using System.ComponentModel;
using Microsoft.OpenApi;
using System.Diagnostics;
using OpenTelemetry.Exporter;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

var builder = WebApplication.CreateBuilder(args);

// Описываем маршруты Minimal API и включаем комментарии к моделям в документацию Swagger.
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1",
        new OpenApiInfo
        {
            Title = "Учебный шлюз ЕРИР",
            Version = "v1",
            Description = "Имитация приёма данных с управляемой задержкой и ошибкой HTTP 503."
        });
    options.IncludeXmlComments(Path.Combine(AppContext.BaseDirectory, "Erir.Mock.Api.xml"));
});


// Полный адрес приёма трассировок Collector по OTLP/HTTP.
var endpoint =
    builder.Configuration["OTEL_EXPORTER_OTLP_TRACES_ENDPOINT"]
    ?? "http://localhost:4318/v1/traces";

// Связываем входящий HTTP-запрос с пользовательской операцией обработки в одной трассировке.
builder.Services.AddOpenTelemetry()
    .ConfigureResource(resource => resource
        .AddService("erir-gateway-mock"))
    .WithTracing(tracing => tracing
        .AddAspNetCoreInstrumentation()
        .AddSource(MockTelemetry.SourceName)
        .AddOtlpExporter(options =>
        {
            options.Protocol = OtlpExportProtocol.HttpProtobuf;
            options.Endpoint = new Uri(endpoint);
        }));

var app = builder.Build();

// Учебная документация доступна и при локальном запуске, и в контейнере:
// /swagger — интерфейс выполнения запросов, /swagger/v1/swagger.json — описание OpenAPI.
app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("v1/swagger.json", "Учебный шлюз ЕРИР v1");
});

// Имитируем обработку запроса: задержку, отказ HTTP 503 или подтверждение HTTP 202.
// Подтверждение относится только к учебному шлюзу и не означает регистрацию в ЕРИР.
app.MapPost(
        "/internal/submissions",
        async Task<IResult> (
            GatewaySubmission request,
            CancellationToken cancellationToken) =>
        {
            using var activity = MockTelemetry.Source.StartActivity(
                "erir.mock.process");

            await Task.Delay(
                request.Slow ? 1800 : 90,
                cancellationToken);

            if (request.Fail)
            {
                return Results.StatusCode(
                    StatusCodes.Status503ServiceUnavailable);
            }

            return Results.Accepted(value: new { receiptId = Guid.NewGuid(), status = "accepted" });
        })
    .WithSummary("Принять данные в учебном шлюзе")
    .WithDescription(
        "Возвращает подтверждение приёма. При slow=true задержка составляет 1800 мс, при fail=true возвращается HTTP 503. Регистрация в настоящем ЕРИР не выполняется.")
    .Produces(StatusCodes.Status202Accepted)
    .Produces(StatusCodes.Status400BadRequest)
    .Produces(StatusCodes.Status503ServiceUnavailable);

app.Run();

/// <summary>
/// Входные данные учебного шлюза; структура совпадает с запросом основного API.
/// </summary>
/// <param name="Operation">Название бизнес-операции: creative.register, invoice.register или statistics.submit.</param>
/// <param name="EntityId">Идентификатор креатива, акта или набора статистики, передаваемого в операции.</param>
/// <param name="Slow">Если true, учебный шлюз увеличивает время обработки с 90 до 1800 мс.</param>
/// <param name="Fail">Если true, учебный шлюз возвращает HTTP 503 вместо подтверждения приёма.</param>
public sealed record GatewaySubmission(
    string Operation,
    string EntityId,
    [property: DefaultValue(false)] bool Slow,
    [property: DefaultValue(false)] bool Fail);

/// <summary>
/// Предоставляет источник пользовательских операций трассировки учебного шлюза.
/// </summary>
public static class MockTelemetry
{
    /// <summary>
    /// Имя источника, зарегистрированного в настройке OpenTelemetry через AddSource.
    /// </summary>
    public const string SourceName = "Erir.Mock.Processing";

    /// <summary>
    /// Общий источник операций erir.mock.process для измерения времени обработки запроса.
    /// </summary>
    public static readonly ActivitySource Source = new(SourceName);
}