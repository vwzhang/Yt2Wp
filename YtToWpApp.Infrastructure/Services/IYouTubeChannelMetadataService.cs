namespace YtToWpApp.Infrastructure.Services;

public interface IYouTubeChannelMetadataService
{
    Task<YouTubeChannelMetadata?> GetByHandleAsync(string handle, CancellationToken cancellationToken = default);
}
