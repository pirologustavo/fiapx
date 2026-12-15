using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Net.Mail;
using Microsoft.EntityFrameworkCore;
using Prometheus;

namespace FiapX.Api;

public sealed class VideoWorker(IServiceScopeFactory scopes, IConfiguration config, ILogger<VideoWorker> logger, FailureNotifier notifier) : BackgroundService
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
                // A transação curta e SKIP LOCKED permitem várias réplicas sem disputar o mesmo job.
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
                    await new VideoProcessor().ProcessAsync(job.InputPath, zipPath, stoppingToken);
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
                    if (failed is not null) { failed.Status = JobStatus.Failed; failed.Error = "Falha no processamento. Tente enviar o vídeo novamente."; failed.CompletedAt = DateTime.UtcNow; await failDb.SaveChangesAsync(stoppingToken); }
                    FailedJobs.Inc();
                    if (failed is not null)
                    {
                        var email = await failDb.Users.Where(x => x.Id == failed.UserId).Select(x => x.Email).SingleOrDefaultAsync(stoppingToken);
                        if (email is not null) await notifier.NotifyAsync(email, failed.Id, stoppingToken);
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogError(ex, "Erro no worker; nova tentativa em 2 segundos"); await Task.Delay(2000, stoppingToken); }
        }
    }
}

public sealed class FailureNotifier(IConfiguration config, ILogger<FailureNotifier> logger)
{
    public async Task NotifyAsync(string email, Guid jobId, CancellationToken cancellationToken)
    {
        var host = config["Smtp:Host"];
        if (string.IsNullOrWhiteSpace(host)) { logger.LogInformation("SMTP não configurado; falha do job {JobId} pode ser consultada em GET /videos", jobId); return; }
        using var client = new SmtpClient(host, config.GetValue("Smtp:Port", 1025)) { EnableSsl = config.GetValue("Smtp:EnableSsl", false) };
        var username = config["Smtp:Username"];
        if (!string.IsNullOrEmpty(username)) client.Credentials = new NetworkCredential(username, config["Smtp:Password"]);
        using var message = new MailMessage(config["Smtp:From"] ?? "fiapx@localhost", email, "FIAP X: falha no processamento", $"Não foi possível processar o vídeo {jobId}. Consulte o status na aplicação.");
        await client.SendMailAsync(message, cancellationToken);
    }
}

public sealed class VideoProcessor
{
    public async Task ProcessAsync(string input, string zipPath, CancellationToken cancellationToken)
    {
        var temp = Path.Combine(Path.GetTempPath(), "fiapx-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            var start = new ProcessStartInfo("ffmpeg") { RedirectStandardError = true, RedirectStandardOutput = true, UseShellExecute = false };
            foreach (var arg in new[] { "-i", input, "-vf", "fps=1", "-y", Path.Combine(temp, "frame_%04d.png") }) start.ArgumentList.Add(arg);
            using var process = Process.Start(start) ?? throw new InvalidOperationException("Não foi possível iniciar o FFmpeg.");
            var stderr = process.StandardError.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);
            var error = await stderr;
            if (process.ExitCode != 0) throw new InvalidOperationException("FFmpeg: " + error[..Math.Min(error.Length, 1000)]);
            var frames = Directory.GetFiles(temp, "*.png");
            if (frames.Length == 0) throw new InvalidOperationException("Nenhum frame foi extraído.");
            await using var output = File.Create(zipPath);
            using var archive = new ZipArchive(output, ZipArchiveMode.Create);
            foreach (var frame in frames) archive.CreateEntryFromFile(frame, Path.GetFileName(frame), CompressionLevel.Fastest);
        }
        finally { Directory.Delete(temp, true); }
    }
}
