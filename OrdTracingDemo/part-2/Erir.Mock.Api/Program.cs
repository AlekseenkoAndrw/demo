using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi;
using OpenTelemetry.Exporter;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

var builder = WebApplication.CreateBuilder(args);

// Если JSON не удалось разобрать, запрос завершится с кодом 400 ещё до шага erir.mock.process.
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
            Title = "Учебный шлюз ЕРИР",
            Version = "v1",
            Description = "Имитация приёма данных с управляемой задержкой и ошибкой HTTP 503."
        });

    options.IncludeXmlComments(Path.Combine(AppContext.BaseDirectory, "Erir.Mock.Api.xml"));
});

var endpoint = builder.Configuration["OTEL_EXPORTER_OTLP_TRACES_ENDPOINT"]
               ?? "http://localhost:4318/v1/traces";

// ASP.NET Core читает traceparent из запроса API. В Jaeger под входящим POST
// будет виден ещё один шаг, erir.mock.process, который мы добавили в контроллере.
builder.Services.AddOpenTelemetry()
    .ConfigureResource(resource => resource.AddService("erir-gateway-mock"))
    .WithTracing(tracing => tracing
        .AddAspNetCoreInstrumentation()
        .AddSource(MockTelemetry.SourceName)
        .AddOtlpExporter(options =>
        {
            options.Protocol = OtlpExportProtocol.HttpProtobuf;
            options.Endpoint = new Uri(endpoint);
        }));

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("v1/swagger.json", "Учебный шлюз ЕРИР v1");
});

app.MapControllers();
app.Run();