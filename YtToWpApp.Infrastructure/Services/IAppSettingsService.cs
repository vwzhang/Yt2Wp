using YtToWpApp.Infrastructure.Options;

namespace YtToWpApp.Infrastructure.Services;

public interface IAppSettingsService
{
    Task<WordPressSettingsState> GetWordPressSettingsAsync(CancellationToken cancellationToken = default);
    Task<WordPressOptions> GetWordPressOptionsAsync(CancellationToken cancellationToken = default);
    Task SaveWordPressSettingsAsync(WordPressSettingsUpdate update, CancellationToken cancellationToken = default);
}

public sealed record WordPressSettingsState(
    string SiteUrl,
    string Username,
    bool HasApplicationPassword,
    bool IsConfigured);

public sealed record WordPressSettingsUpdate(
    string SiteUrl,
    string Username,
    string? ApplicationPassword);
