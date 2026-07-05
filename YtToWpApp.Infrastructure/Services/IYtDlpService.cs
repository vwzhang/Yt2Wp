using YtToWpApp.Core.Entities;

namespace YtToWpApp.Infrastructure.Services;

public interface IYtDlpService
{
    Task<IReadOnlyList<YtDlpVideoMetadata>> GetRecentUploadsAsync(Channel channel, CancellationToken cancellationToken = default);
    Task<string> DownloadAudioAsync(VideoItem video, CancellationToken cancellationToken = default);
}
