using FiapX.Application.Abstractions;
using FiapX.Domain.Videos;
using FiapX.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Prometheus;

namespace FiapX.Worker;

public sealed class VideoWorker(IServiceScopeFactory scopes, IConfiguration config, ILogger<VideoWorker> logger) : BackgroundService
{
    private static readonly Counter ProcessedJobs = Metrics.CreateCounter("fiapx_video_jobs_completed_total", "Vídeos processados com sucesso.");
    private static readonly Counter FailedJobs = Metrics.CreateCounter("fiapx_video_jobs_failed_total", "Vídeos cujo processamento falhou.");

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var claimed = await db.Jobs.FromSqlRaw("""
                    UPDATE "Jobs" SET "Status" = {0}
                    WHERE "Id" = (SELECT "Id" FROM "Jobs" WHERE "Status" = {1} ORDER BY "CreatedAt" FOR UPDATE SKIP LOCKED LIMIT 1)
                    RETURNING *
                    """, JobStatus.Processing, JobStatus.Queued).AsNoTracking().ToListAsync(stoppingToken);
                var job = claimed.FirstOrDefault();
                if (job is null) { await Task.Delay(1000, stoppingToken); continue; }
                try
                {
                    var outputDir = config["Storage:Outputs"] ?? "/data/outputs";
                    Directory.CreateDirectory(outputDir);
                    var zipPath = Path.Combine(outputDir, $"{job.Id:N}.zip");
                    var processor = scope.ServiceProvider.GetRequiredService<IVideoProcessor>();
                    await processor.ProcessAsync(job.InputPath, zipPath, stoppingToken);
                    await using var updateScope = scopes.CreateAsyncScope();
                    var updateDb = updateScope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var current = await updateDb.Jobs.FindAsync([job.Id], stoppingToken);
                    if (current is null) continue;
                    current.Status = JobStatus.Completed; current.OutputPath = zipPath; current.CompletedAt = DateTime.UtcNow;
                    await updateDb.SaveChangesAsync(stoppingToken);
                    ProcessedJobs.Inc();
                    File.Delete(job.InputPath);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Falha ao processar vídeo {JobId}", job.Id);
                    await using var failScope = scopes.CreateAsyncScope();
                    var failDb = failScope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var failed = await failDb.Jobs.FindAsync([job.Id], stoppingToken);
                    if (failed is not null)
                    {
                        failed.Status = JobStatus.Failed;
                        failed.Error = "Falha no processamento. Tente enviar o vídeo novamente.";
                        failed.CompletedAt = DateTime.UtcNow;
                        await failDb.SaveChangesAsync(stoppingToken);
                        FailedJobs.Inc();
                        var email = await failDb.Users.Where(x => x.Id == failed.UserId).Select(x => x.Email).SingleOrDefaultAsync(stoppingToken);
                        if (email is not null) await failScope.ServiceProvider.GetRequiredService<IFailureNotifier>().NotifyAsync(email, failed.Id, stoppingToken);
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogError(ex, "Erro no worker; nova tentativa em 2 segundos"); await Task.Delay(2000, stoppingToken); }
        }
    }
}
