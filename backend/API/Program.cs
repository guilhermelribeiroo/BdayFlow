using System.Text.Json.Serialization;
using BdayFlow.API.ErrorHandling;
using BdayFlow.API.Health;
using BdayFlow.API.OpenApi;
using BdayFlow.API.Time;
using BdayFlow.Application;
using BdayFlow.Infrastructure;
using BdayFlow.Infrastructure.Observability;
using BdayFlow.Infrastructure.Persistence;
using OpenTelemetry.Trace;
using OpenTelemetry.Metrics;

var builder = WebApplication.CreateBuilder(args);

// Fuso de Brasília para idade e aniversário (o domínio usa TimeProvider.GetLocalNow()).
builder.Services.AddSingleton<TimeProvider, RelogioBrasil>();

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddBdayFlowObservability(builder.Configuration, BdayFlowDiagnostics.ServiceNameApi);
builder.Services.ConfigureOpenTelemetryTracerProvider(t => t.AddAspNetCoreInstrumentation(o =>
    o.Filter = ctx => !ctx.Request.Path.StartsWithSegments("/health")));
builder.Services.ConfigureOpenTelemetryMeterProvider(m => m.AddAspNetCoreInstrumentation());

builder.Services
    .AddControllers(opcoes =>
    {
        // Obrigatoriedade é validada pelo FluentValidation, com mensagens em português.
        opcoes.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
    })
    .AddJsonOptions(opcoes =>
    {
        // Enums como texto (ex.: "Feminino"); números são rejeitados.
        opcoes.JsonSerializerOptions.Converters.Add(
            new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false));
    })
    .ConfigureApiBehaviorOptions(opcoes =>
    {
        opcoes.InvalidModelStateResponseFactory = ErrosDeModelo.CriarResposta;
    });

builder.Services.ConfigureHttpJsonOptions(opcoes =>
{
    opcoes.SerializerOptions.Converters.Add(
        new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false));
});

builder.Services.AddProblemDetails(opcoes =>
{
    opcoes.CustomizeProblemDetails = ProblemasHttp.Traduzir;
});
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.AddHealthChecks()
    .AddCheck<BancoDeDadosHealthCheck>("banco-de-dados");

builder.Services.AddOpenApi("v1", opcoes =>
{
    opcoes.AddDocumentTransformer((documento, contexto, cancellationToken) =>
    {
        documento.Info ??= new();
        documento.Info.Title = "BdayFlow API";
        documento.Info.Version = "v1";
        documento.Info.Description =
            "Cadastro de usuários e endereços do BdayFlow. Erros seguem o formato Problem Details (RFC 9457).";
        return Task.CompletedTask;
    });
    opcoes.AddOperationTransformer<ExemplosOpenApiTransformer>();
});

var app = builder.Build();

// Migrations e dados de exemplo na subida; podem ser desligados com Database:Inicializar=false
// (os testes de integração controlam o próprio banco).
if (app.Configuration.GetValue("Database:Inicializar", true))
{
    await DatabaseInitializer.InicializarAsync(app.Services);
}

app.UseExceptionHandler();
app.UseStatusCodePages();

// A documentação fica disponível em qualquer ambiente, inclusive no container.
app.MapOpenApi();
app.UseSwaggerUI(opcoes =>
{
    opcoes.SwaggerEndpoint("/openapi/v1.json", "BdayFlow API v1");
    opcoes.RoutePrefix = "swagger";
});

app.MapHealthChecks("/health");
app.MapControllers();

app.Run();

// Necessário para os testes de integração (WebApplicationFactory<Program>).
public partial class Program;
