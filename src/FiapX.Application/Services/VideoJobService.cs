using FiapX.Application.Abstractions;
using FiapX.Domain.Videos;

namespace FiapX.Application.Services;

public sealed record EnqueueVideoResult(VideoJob? Job, string? Error)
{
    public bool Success => Job is not null;
}

public sealed class VideoJobService(IVideoJobRepository jobs, IVideoFileStore files, long maxUploadBytes)
{
    private static readonly HashSet<string> AllowedExtensions = [".mp4", ".avi", ".mov", ".mkv", ".wmv", ".flv", ".webm"];

    public async Task<EnqueueVideoResult> EnqueueAsync(Guid userId, string originalName, long length, Stream content, CancellationToken cancellationToken)
    {
        var extension = Path.GetExtension(originalName).ToLowerInvariant();
        if (length <= 0) return new(null, "Envie um arquivo de vídeo.");
        if (!AllowedExtensions.Contains(extension)) return new(null, "Formato de vídeo não suportado.");
        if (length > maxUploadBytes) return new(null, "Vídeo excede o limite de tamanho.");

        var id = Guid.NewGuid();
        var inputPath = await files.SaveUploadAsync(id, extension, content, cancellationToken);
        var job = new VideoJob { Id = id, UserId = userId, OriginalName = Path.GetFileName(originalName), InputPath = inputPath, Status = JobStatus.Queued };
        try
        {
            await jobs.AddAsync(job, cancellationToken);
            return new(job, null);
        }
        catch
        {
            await files.DeleteUploadAsync(inputPath, cancellationToken);
            throw;
        }
    }

    public Task<IReadOnlyList<VideoJob>> ListAsync(Guid userId, CancellationToken cancellationToken) => jobs.ListByUserAsync(userId, cancellationToken);
    public Task<VideoJob?> FindAsync(Guid jobId, Guid userId, CancellationToken cancellationToken) => jobs.FindByUserAsync(jobId, userId, cancellationToken);
}
