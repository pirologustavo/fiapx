using FiapX.Application.Abstractions;
using Microsoft.Extensions.Configuration;

namespace FiapX.Infrastructure.Storage;

public sealed class LocalVideoFileStore(IConfiguration configuration) : IVideoFileStore
{
    private string UploadDirectory => configuration["Storage:Uploads"] ?? "/data/uploads";
    private string OutputDirectory => configuration["Storage:Outputs"] ?? "/data/outputs";

    public async Task<string> SaveUploadAsync(Guid id, string extension, Stream content, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(UploadDirectory);
        var path = Path.Combine(UploadDirectory, $"{id:N}{extension}");
        await using var output = File.Create(path);
        await content.CopyToAsync(output, cancellationToken);
        return path;
    }

    public string GetOutputPath(Guid id) => Path.Combine(OutputDirectory, $"{id:N}.zip");

    public Task DeleteUploadAsync(string path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (File.Exists(path)) File.Delete(path);
        return Task.CompletedTask;
    }
}
