using FiapX.Api;
using FiapX.Application.Abstractions;
using FiapX.Infrastructure.Notifications;
using FiapX.Infrastructure.Processing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FiapX.Api.Tests;

public class VideoProcessorTests
{
    [Fact]
    public async Task ProcessAsync_RejectsMissingVideo()
    {
        var processor = new VideoProcessor();
        await Assert.ThrowsAnyAsync<Exception>(() => processor.ProcessAsync("missing-video.mp4", Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".zip"), CancellationToken.None));
    }

    [Fact]
    public void PasswordHash_CanBeVerifiedWithoutStoringPlainText()
    {
        const string password = "senha-local-segura";
        var hash = BCrypt.Net.BCrypt.HashPassword(password);
        Assert.NotEqual(password, hash);
        Assert.True(BCrypt.Net.BCrypt.Verify(password, hash));
        Assert.False(BCrypt.Net.BCrypt.Verify("outra-senha", hash));
    }

    [Fact]
    public async Task FailureNotifier_IsOptionalWhenSmtpIsNotConfigured()
    {
        var notifier = new FailureNotifier(new ConfigurationBuilder().Build(), NullLogger<FailureNotifier>.Instance);
        await notifier.NotifyAsync("dev@example.test", Guid.NewGuid(), CancellationToken.None);
    }
}
