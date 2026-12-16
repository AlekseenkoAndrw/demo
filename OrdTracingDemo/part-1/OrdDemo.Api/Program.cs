using Microsoft.OpenApi;
using System.Diagnostics;
using OrdDemo.Api;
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
            Title = "Учебный API ОРД",
            Version = "v1",
            Description = "Передача креативов, актов и статистики в учебный шлюз. Реальный ЕРИР не вызывается."
        });
    options.IncludeXmlComments(Path.Combine(AppContext.BaseDirectory, "OrdDemo.Api.xml"));
});


// Полный адрес приёма трассировок Collector по OTLP/HTTP, включая путь /v1/traces.
var endpoint =
    builder.Configuration["OTEL_EXPORTER_OTLP_TRACES_ENDPOINT"]
    ?? "http://localhost:4318/v1/traces";

// Одно хранилище на весь процесс сохраняет документы между HTTP-запросами.
builder.Services.AddSingleton<OrdRepository>();

// Адрес шлюза переопределяется через ErirMock__BaseUrl при запуске в Docker.
builder.Services.AddHttpClient<OrdRegistrationService>(client =>
{
    client.BaseAddress = new Uri(
        builder.Configuration["ErirMock:BaseUrl"]
        ?? "http://localhost:5202");

    client.Timeout = TimeSpan.FromSeconds(5);
});

// Собираем входящие и исходящие HTTP-операции и операции из OrdTelemetry.Source.
builder.Services.AddOpenTelemetry()
    .ConfigureResource(resource => resource
        .AddService("mediascout-demo-api"))
    .WithTracing(tracing => tracing
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddSource(OrdTelemetry.SourceName)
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
    options.SwaggerEndpoint("v1/swagger.json", "Учебный API ОРД v1");
});

// Преобразуем запрос на передачу креатива в общую команду обработки.
app.MapPost("/api/creatives",
        (
                RegisterCreativeRequest request,
                OrdRegistrationService service,
                CancellationToken ct) =>
            SubmitAsync(
                service,
                new OrdCommand(
                    EntityType: OrdEntityType.Creative,
                    EntityId: request.CreativeId,
                    ContractId: request.ContractId,
                    Slow: request.Slow,
                    Fail: request.Fail),
                ct))
    .WithSummary("Передать креатив")
    .WithDescription(
        "Принимает креатив и передаёт его учебному шлюзу. Параметр slow увеличивает задержку, fail вызывает ошибку шлюза.")
    .Produces(StatusCodes.Status202Accepted)
    .Produces(StatusCodes.Status400BadRequest)
    .ProducesProblem(StatusCodes.Status502BadGateway)
    .ProducesProblem(StatusCodes.Status504GatewayTimeout);

// Передаём акт с суммой и идентификатором связанного договора.
app.MapPost("/api/invoices",
        (
                RegisterInvoiceRequest request,
                OrdRegistrationService service,
                CancellationToken ct) =>
            SubmitAsync(
                service,
                new OrdCommand(
                    EntityType: OrdEntityType.Invoice,
                    EntityId: request.InvoiceId,
                    ContractId: request.ContractId,
                    Amount: request.Amount,
                    Slow: request.Slow,
                    Fail: request.Fail),
                ct))
    .WithSummary("Передать акт")
    .WithDescription(
        "Проверяет положительную сумму акта и передаёт данные учебному шлюзу. Параметр slow увеличивает задержку, fail вызывает ошибку шлюза.")
    .Produces(StatusCodes.Status202Accepted)
    .Produces(StatusCodes.Status400BadRequest)
    .ProducesProblem(StatusCodes.Status502BadGateway)
    .ProducesProblem(StatusCodes.Status504GatewayTimeout);

// Передаём количество показов и ссылки на креатив и акт.
app.MapPost("/api/statistics",
        (
                SubmitStatisticsRequest request,
                OrdRegistrationService service,
                CancellationToken ct) =>
            SubmitAsync(
                service,
                new OrdCommand(
                    EntityType: OrdEntityType.Statistics,
                    EntityId: request.StatisticsId,
                    CreativeId: request.CreativeId,
                    InvoiceId: request.InvoiceId,
                    Impressions: request.Impressions,
                    Slow: request.Slow,
                    Fail: request.Fail),
                ct))
    .WithSummary("Передать статистику показов")
    .WithDescription(
        "Проверяет неотрицательное количество показов и передаёт статистику учебному шлюзу. Параметр slow увеличивает задержку, fail вызывает ошибку шлюза.")
    .Produces(StatusCodes.Status202Accepted)
    .Produces(StatusCodes.Status400BadRequest)
    .ProducesProblem(StatusCodes.Status502BadGateway)
    .ProducesProblem(StatusCodes.Status504GatewayTimeout);


app.Run();

// Проверяет основные поля и передаёт команду сервису обработки.
// Возвращает HTTP 202 при приёме шлюзом, 400 при некорректных данных,
// 502 при ошибке обращения к шлюзу или 504 при истечении времени ожидания.
static async Task<IResult> SubmitAsync(
    OrdRegistrationService service,
    OrdCommand command,
    CancellationToken cancellationToken)
{
    if (string.IsNullOrWhiteSpace(command.EntityId) ||
        command.EntityType == OrdEntityType.Invoice && (command.Amount is null or <= 0) ||
        command.EntityType == OrdEntityType.Statistics && (command.Impressions is null or < 0))
    {
        return Results.BadRequest(new { error = "invalid_data" });
    }

    try
    {
        var operationId = await service.SubmitAsync(
            command,
            cancellationToken);

        return Results.Accepted(value: new
        {
            operationId, status = "submitted_to_gateway", traceId = Activity.Current?.TraceId.ToString()
        });
    }
    catch (HttpRequestException)
    {
        return Results.Problem(
            title: "Ошибка передачи данных во внешний сервис",
            statusCode: StatusCodes.Status502BadGateway,
            extensions: new Dictionary<string, object?> { ["traceId"] = Activity.Current?.TraceId.ToString() });
    }
    catch (OperationCanceledException)
        when (!cancellationToken.IsCancellationRequested)
    {
        return Results.Problem(
            title: "Превышено время ожидания внешнего сервиса",
            statusCode: StatusCodes.Status504GatewayTimeout);
    }
}