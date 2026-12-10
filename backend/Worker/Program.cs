using BdayFlow.Worker;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddBdayFlowWorker(builder.Configuration);

var app = builder.Build();
app.MapHealthChecks("/health");

await app.RunAsync();
