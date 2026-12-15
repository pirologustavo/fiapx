using FiapX.Infrastructure;
using FiapX.Worker;
using Prometheus;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddFiapXInfrastructure(builder.Configuration);
builder.Services.AddHostedService<VideoWorker>();
builder.Services.AddHealthChecks();
var app = builder.Build();
app.MapHealthChecks("/health");
app.UseMetricServer();
app.UseHttpMetrics();
app.Run();
