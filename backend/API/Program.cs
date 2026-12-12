using BdayFlow.API;
using BdayFlow.API.ErrorHandling;
using BdayFlow.API.Health;
using BdayFlow.API.OpenApi;
using BdayFlow.Application;
using BdayFlow.Infrastructure;
using BdayFlow.Infrastructure.Enderecos;
using BdayFlow.Infrastructure.Observability;
using BdayFlow.Infrastructure.Persistence;
using OpenTelemetry.Trace;
using OpenTelemetry.Metrics;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddConsultaCepBackend(builder.Configuration);
builder.Services.AddBdayFlowObservability(builder.Configuration, BdayFlowDiagnostics.ServiceNameApi);
builder.Services.ConfigureOpenTelemetryTracerProvider(t => t.AddAspNetCoreInstrumentation(o =>
    o.Filter = ctx => !ctx.Request.Path.StartsWithSegments("/health")));
builder.Services.ConfigureOpenTelemetryMeterProvider(m => m.AddAspNetCoreInstrumentation());

builder.Services
    .AddControllers(opcoes =>
    {
        // Obrigatoriedade é validada pelo FluentValidation, com mensagens em português.
        opcoes.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;

        // Traduz na origem as mensagens de binding do framework (corpo ausente,
        // valor não numérico etc.), em vez de tentar reconhecer o texto em inglês.
        ErrosDeModelo.LocalizarMensagensDeBinding(opcoes.ModelBindingMessageProvider);
    })
    .AddJsonOptions(opcoes =>
    {
        OpcoesJson.Configurar(opcoes.JsonSerializerOptions);

        // Não expõe ao cliente as mensagens internas do System.Text.Json (em inglês).
        // O erro de deserialização fica como JsonException e vira uma mensagem em português.
        opcoes.AllowInputFormatterExceptionMessages = false;
    })
    .ConfigureApiBehaviorOptions(opcoes =>
    {
        opcoes.InvalidModelStateResponseFactory = ErrosDeModelo.CriarResposta;
    });

builder.Services.ConfigureHttpJsonOptions(opcoes =>
    OpcoesJson.Configurar(opcoes.SerializerOptions));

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

// Migrations na subida, desligadas por padrão no código e ligadas no compose
// (os testes de integração controlam o próprio banco). O seed de demonstração é
// uma decisão separada (Database:SeedDemo) para não inserir dados fictícios em
// um banco real apenas porque as migrations estão habilitadas.
if (app.Configuration.GetValue("Database:Inicializar", false))
{
    await DatabaseInitializer.InicializarAsync(
        app.Services,
        app.Configuration.GetValue("Database:SeedDemo", false));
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
