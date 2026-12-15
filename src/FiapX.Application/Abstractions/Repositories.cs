using FiapX.Domain.Users;
using FiapX.Domain.Videos;

namespace FiapX.Application.Abstractions;

public interface IUserRepository
{
    Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken);
    Task<AppUser?> FindByEmailAsync(string email, CancellationToken cancellationToken);
    Task AddAsync(AppUser user, CancellationToken cancellationToken);
}

public interface IVideoJobRepository
{
    Task AddAsync(VideoJob job, CancellationToken cancellationToken);
    Task<IReadOnlyList<VideoJob>> ListByUserAsync(Guid userId, CancellationToken cancellationToken);
    Task<VideoJob?> FindByUserAsync(Guid jobId, Guid userId, CancellationToken cancellationToken);
}

public interface IVideoFileStore
{
    Task<string> SaveUploadAsync(Guid id, string extension, Stream content, CancellationToken cancellationToken);
    string GetOutputPath(Guid id);
    Task DeleteUploadAsync(string path, CancellationToken cancellationToken);
}

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string hash);
}
