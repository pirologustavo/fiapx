namespace FiapX.Application.Abstractions;

public interface IVideoProcessor
{
    Task ProcessAsync(string input, string zipPath, CancellationToken cancellationToken);
}

public interface IFailureNotifier
{
    Task NotifyAsync(string email, Guid jobId, CancellationToken cancellationToken);
}
