using BdayFlow.Infrastructure.Observability;
using BdayFlow.Worker;
using Microsoft.AspNetCore.Builder;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddBdayFlowWorker(builder.Configuration);
builder.Services.AddBdayFlowObservability(builder.Configuration, BdayFlowDiagnostics.ServiceNameWorker);
builder.Services.ConfigureOpenTelemetryTracerProvider(t => t.AddAspNetCoreInstrumentation(o =>
    o.Filter = ctx => !ctx.Request.Path.StartsWithSegments("/health")));
builder.Services.ConfigureOpenTelemetryMeterProvider(m => m.AddAspNetCoreInstrumentation());

var app = builder.Build();
app.MapHealthChecks("/health");

await app.RunAsync();
