using YtToWpApp.Core.Entities;

namespace YtToWpApp.Infrastructure.Services;

public interface IChannelService
{
    Task<IReadOnlyList<Channel>> GetChannelsAsync(CancellationToken cancellationToken = default);
    Task<Channel?> GetChannelAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Channel> SaveChannelAsync(ChannelInput input, CancellationToken cancellationToken = default);
    Task DeleteChannelAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<VideoItem>> GetVideosAsync(int take = 100, CancellationToken cancellationToken = default);
    Task<int> ProcessChannelsAsync(CancellationToken cancellationToken = default);
    Task<int> ProcessDiscoveredVideosAsync(CancellationToken cancellationToken = default);
    Task<int> ProcessDownloadedVideosAsync(CancellationToken cancellationToken = default);
    Task RetryVideoAsync(Guid id, CancellationToken cancellationToken = default);
    Task DeleteVideoAsync(Guid id, CancellationToken cancellationToken = default);
    Task<int> RetryUnfinishedVideosAsync(CancellationToken cancellationToken = default);
}

public sealed class ChannelInput
{
    public Guid? Id { get; set; }
    public string Handle { get; set; } = string.Empty;
    public string YoutubeHandle { get; set; } = string.Empty;
    public string YoutubeChannelId { get; set; } = string.Empty;
    public string ChannelUrl { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Nickname { get; set; } = string.Empty;
    public string ExcludedTitleKeywords { get; set; } = string.Empty;
    public bool Enabled { get; set; } = true;
}
