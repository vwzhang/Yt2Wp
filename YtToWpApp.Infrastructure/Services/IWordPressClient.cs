using YtToWpApp.Core.Entities;

namespace YtToWpApp.Infrastructure.Services;

public sealed record WordPressPublishResult(int PostId, int MediaId, string PostUrl);

public interface IWordPressClient
{
    Task<WordPressPublishResult> PublishAsync(VideoItem video, CancellationToken cancellationToken = default);
}
