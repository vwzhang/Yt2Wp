using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using YtToWpApp.Infrastructure.Services;

namespace YtToWpApp.Infrastructure.Jobs;

public sealed class WordPressPublishJob(IServiceScopeFactory scopeFactory, ILogger<WordPressPublishJob> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<IChannelService>();
                var count = await service.ProcessDownloadedVideosAsync(stoppingToken);
                if (count > 0)
                {
                    logger.LogInformation("Published {Count} videos to WordPress", count);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "WordPress publish job failed");
            }

            await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
        }
    }
}
