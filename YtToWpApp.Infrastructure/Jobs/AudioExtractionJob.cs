using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using YtToWpApp.Infrastructure.Services;

namespace YtToWpApp.Infrastructure.Jobs;

public sealed class AudioExtractionJob(IServiceScopeFactory scopeFactory, ILogger<AudioExtractionJob> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<IChannelService>();
                var count = await service.ProcessDiscoveredVideosAsync(stoppingToken);
                if (count > 0)
                {
                    logger.LogInformation("Downloaded audio for {Count} videos", count);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Audio extraction job failed");
            }

            await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
        }
    }
}
