using FiapX.Api;
using Microsoft.EntityFrameworkCore;
using Prometheus;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(builder.Configuration.GetConnectionString("Database")));
builder.Services.AddSingleton<VideoProcessor>();
builder.Services.AddSingleton<FailureNotifier>();
builder.Services.AddHostedService<VideoWorker>();
builder.Services.AddHealthChecks();
var app = builder.Build();
app.MapHealthChecks("/health");
app.UseMetricServer();
app.UseHttpMetrics();
app.Run();
