using FiapX.Application.Abstractions;
using FiapX.Domain.Users;
using FiapX.Domain.Videos;
using Microsoft.EntityFrameworkCore;

namespace FiapX.Infrastructure.Persistence;

public sealed class EfUserRepository(AppDbContext db) : IUserRepository
{
    public Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken) => db.Users.AnyAsync(x => x.Email == email, cancellationToken);
    public Task<AppUser?> FindByEmailAsync(string email, CancellationToken cancellationToken) => db.Users.SingleOrDefaultAsync(x => x.Email == email, cancellationToken);
    public async Task AddAsync(AppUser user, CancellationToken cancellationToken) { db.Users.Add(user); await db.SaveChangesAsync(cancellationToken); }
}

public sealed class EfVideoJobRepository(AppDbContext db) : IVideoJobRepository
{
    public async Task AddAsync(VideoJob job, CancellationToken cancellationToken) { db.Jobs.Add(job); await db.SaveChangesAsync(cancellationToken); }
    public async Task<IReadOnlyList<VideoJob>> ListByUserAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.Jobs.Where(x => x.UserId == userId).OrderByDescending(x => x.CreatedAt).ToListAsync(cancellationToken);
    public Task<VideoJob?> FindByUserAsync(Guid jobId, Guid userId, CancellationToken cancellationToken) =>
        db.Jobs.SingleOrDefaultAsync(x => x.Id == jobId && x.UserId == userId, cancellationToken);
}

public sealed class BCryptPasswordHasher : IPasswordHasher
{
    public string Hash(string password) => BCrypt.Net.BCrypt.HashPassword(password);
    public bool Verify(string password, string hash) => BCrypt.Net.BCrypt.Verify(password, hash);
}
