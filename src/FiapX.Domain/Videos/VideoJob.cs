namespace FiapX.Domain.Videos;

public enum JobStatus { Queued, Processing, Completed, Failed }

public sealed class VideoJob
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string OriginalName { get; set; } = "";
    public string InputPath { get; set; } = "";
    public string? OutputPath { get; set; }
    public JobStatus Status { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }
    public string? Error { get; set; }
}
