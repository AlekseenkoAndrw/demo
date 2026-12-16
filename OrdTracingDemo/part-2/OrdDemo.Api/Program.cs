using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi;
using OpenTelemetry.Exporter;
using OpenTelemetry.Logs;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using OrdDemo.Api;

var builder = WebApplication.CreateBuilder(args);

// Если тело запроса не удалось разобрать, API сразу вернёт 400.
// Сумму акта и количество показов проверяем уже в контроллерах.
builder.Services
    .AddControllers(options =>
        options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true)
    .ConfigureApiBehaviorOptions(options =>
    {
        options.SuppressMapClientErrors = true;
        options.InvalidModelStateResponseFactory = _ => new BadRequestResult();
    });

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

var endpoint = builder.Configuration["OTEL_EXPORTER_OTLP_TRACES_ENDPOINT"]
               ?? "http://localhost:4318/v1/traces";

// Контроллер отдаёт клиенту номер операции, а обработчик меняет её статус.
// Чтобы GET увидел результат, оба работают с одним экземпляром очереди.
builder.Services.AddSingleton<OrdRepository>();
builder.Services.AddSingleton<InvoiceQueue>();
builder.Services.AddHostedService<InvoiceWorker>();

builder.Logging.AddOpenTelemetry(options =>
{
    // InvoiceId и OperationId берём из BeginScope. TraceId и SpanId OpenTelemetry
    // добавляет из Activity.Current в момент записи сообщения.
    options.IncludeScopes = true;
    options.IncludeFormattedMessage = true;
    options.SetResourceBuilder(ResourceBuilder.CreateDefault().AddService("mediascout-demo-api"));

    options.AddOtlpExporter(exporter =>
    {
        exporter.Protocol = OtlpExportProtocol.HttpProtobuf;
        exporter.Endpoint = new Uri(
            builder.Configuration["OTEL_EXPORTER_OTLP_LOGS_ENDPOINT"] ?? "http://localhost:4318/v1/logs");
    });
});

builder.Services.AddHttpClient<OrdRegistrationService>(client =>
{
    // В Docker Compose адрес контейнера со шлюзом приходит через ErirMock__BaseUrl.
    client.BaseAddress = new Uri(builder.Configuration["ErirMock:BaseUrl"] ?? "http://localhost:5202");
    client.Timeout = TimeSpan.FromSeconds(5);
});

// Дочерние спаны наследуют решение родителя. Для новой трассировки семплер
// делает выбор по TraceId ещё до того, как мы узнаем ответ шлюза.
// В Compose долю задаём через DEMO_SAMPLING_RATIO. Для tail sampling оставляем 1.0,
// чтобы Collector мог выбрать медленные и ошибочные отправки по результату.
builder.Services.AddOpenTelemetry()
    .ConfigureResource(resource => resource.AddService("mediascout-demo-api"))
    .WithTracing(tracing => tracing
        .SetSampler(new ParentBasedSampler(
            new TraceIdRatioBasedSampler(builder.Configuration.GetValue<double>("Demo:SamplingRatio", 1.0))))
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddSource(OrdTelemetry.SourceName)
        .AddOtlpExporter(options =>
        {
            options.Protocol = OtlpExportProtocol.HttpProtobuf;
            options.Endpoint = new Uri(endpoint);
        }));

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("v1/swagger.json", "Учебный API ОРД v1");
});

app.MapControllers();
app.Run();