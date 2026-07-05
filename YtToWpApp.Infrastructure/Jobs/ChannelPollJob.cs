using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using YtToWpApp.Infrastructure.Options;
using YtToWpApp.Infrastructure.Services;

namespace YtToWpApp.Infrastructure.Jobs;

public sealed class ChannelPollJob(
    IServiceScopeFactory scopeFactory,
    IOptions<YtDlpOptions> options,
    ILogger<ChannelPollJob> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromMinutes(Math.Max(1, options.Value.PollingIntervalMinutes));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<IChannelService>();
                var count = await service.ProcessChannelsAsync(stoppingToken);
                logger.LogInformation("Polled {Count} channels", count);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Channel poll job failed");
            }

            await Task.Delay(interval, stoppingToken);
        }
    }
}
