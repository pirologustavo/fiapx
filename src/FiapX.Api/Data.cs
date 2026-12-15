using Microsoft.EntityFrameworkCore;

namespace FiapX.Api;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<VideoJob> Jobs => Set<VideoJob>();
    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<AppUser>().HasIndex(x => x.Email).IsUnique();
        model.Entity<VideoJob>().HasIndex(x => new { x.Status, x.CreatedAt });
        model.Entity<VideoJob>().HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId);
    }
}
public sealed class AppUser { public Guid Id { get; set; } = Guid.NewGuid(); public string Email { get; set; } = ""; public string PasswordHash { get; set; } = ""; }
public enum JobStatus { Queued, Processing, Completed, Failed }
public sealed class VideoJob
{
    public Guid Id { get; set; } public Guid UserId { get; set; } public string OriginalName { get; set; } = "";
    public string InputPath { get; set; } = ""; public string? OutputPath { get; set; } public JobStatus Status { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow; public DateTime? CompletedAt { get; set; } public string? Error { get; set; }
}
public sealed record RegisterRequest(string Email, string Password);
public sealed record LoginRequest(string Email, string Password);
