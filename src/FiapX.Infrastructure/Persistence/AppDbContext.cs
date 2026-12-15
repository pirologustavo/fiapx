using FiapX.Domain.Users;
using FiapX.Domain.Videos;
using Microsoft.EntityFrameworkCore;

namespace FiapX.Infrastructure.Persistence;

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
