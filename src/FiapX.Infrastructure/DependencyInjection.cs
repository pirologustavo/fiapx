using FiapX.Application.Abstractions;
using FiapX.Application.Services;
using FiapX.Infrastructure.Notifications;
using FiapX.Infrastructure.Persistence;
using FiapX.Infrastructure.Processing;
using FiapX.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FiapX.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddFiapXInfrastructure(this IServiceCollection services, IConfiguration configuration, bool useInMemoryDatabase = false)
    {
        services.AddDbContext<AppDbContext>(options =>
        {
            if (useInMemoryDatabase) options.UseInMemoryDatabase("fiapx-tests");
            else options.UseNpgsql(configuration.GetConnectionString("Database"));
        });
        services.AddSingleton<IVideoProcessor, VideoProcessor>();
        services.AddSingleton<IFailureNotifier, FailureNotifier>();
        services.AddScoped<IUserRepository, EfUserRepository>();
        services.AddScoped<IVideoJobRepository, EfVideoJobRepository>();
        services.AddScoped<UserService>();
        services.AddSingleton<IPasswordHasher, BCryptPasswordHasher>();
        services.AddSingleton<IVideoFileStore, LocalVideoFileStore>();
        services.AddScoped<VideoJobService>(provider => new VideoJobService(
            provider.GetRequiredService<IVideoJobRepository>(),
            provider.GetRequiredService<IVideoFileStore>(),
            configuration.GetValue<long>("Uploads:MaxBytes", 524288000)));
        return services;
    }
}
