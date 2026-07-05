using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using YtToWpApp.Core.Entities;
using YtToWpApp.Infrastructure.Options;

namespace YtToWpApp.Infrastructure.Services;

public sealed class AppSettingsService(AppDbContext dbContext, IOptions<WordPressOptions> wordPressOptions) : IAppSettingsService
{
    private const string WordPressSiteUrlKey = "wordpress.site_url";
    private const string WordPressUsernameKey = "wordpress.username";
    private const string WordPressApplicationPasswordKey = "wordpress.application_password";

    private readonly WordPressOptions _fallbackWordPressOptions = wordPressOptions.Value;

    public async Task<WordPressSettingsState> GetWordPressSettingsAsync(CancellationToken cancellationToken = default)
    {
        var options = await GetWordPressOptionsAsync(cancellationToken);
        return new WordPressSettingsState(
            options.SiteUrl,
            options.Username,
            !string.IsNullOrWhiteSpace(options.ApplicationPassword)
                && !options.ApplicationPassword.Equals("CHANGE_ME", StringComparison.OrdinalIgnoreCase),
            options.IsConfigured);
    }

    public async Task<WordPressOptions> GetWordPressOptionsAsync(CancellationToken cancellationToken = default)
    {
        var values = await dbContext.AppSettings
            .AsNoTracking()
            .Where(s => s.Key == WordPressSiteUrlKey
                || s.Key == WordPressUsernameKey
                || s.Key == WordPressApplicationPasswordKey)
            .ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);

        return new WordPressOptions
        {
            SiteUrl = GetValue(values, WordPressSiteUrlKey, _fallbackWordPressOptions.SiteUrl),
            Username = GetValue(values, WordPressUsernameKey, _fallbackWordPressOptions.Username),
            ApplicationPassword = GetValue(values, WordPressApplicationPasswordKey, _fallbackWordPressOptions.ApplicationPassword)
        };
    }

    public async Task SaveWordPressSettingsAsync(WordPressSettingsUpdate update, CancellationToken cancellationToken = default)
    {
        await UpsertAsync(WordPressSiteUrlKey, update.SiteUrl.Trim(), isSecret: false, cancellationToken);
        await UpsertAsync(WordPressUsernameKey, update.Username.Trim(), isSecret: false, cancellationToken);

        if (!string.IsNullOrWhiteSpace(update.ApplicationPassword))
        {
            await UpsertAsync(WordPressApplicationPasswordKey, update.ApplicationPassword.Trim(), isSecret: true, cancellationToken);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task UpsertAsync(string key, string value, bool isSecret, CancellationToken cancellationToken)
    {
        var setting = await dbContext.AppSettings.FirstOrDefaultAsync(s => s.Key == key, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        if (setting is null)
        {
            dbContext.AppSettings.Add(new AppSetting
            {
                Id = Guid.NewGuid(),
                Key = key,
                Value = value,
                IsSecret = isSecret,
                CreatedAt = now,
                UpdatedAt = now
            });
            return;
        }

        setting.Value = value;
        setting.IsSecret = isSecret;
        setting.UpdatedAt = now;
    }

    private static string GetValue(IReadOnlyDictionary<string, string> values, string key, string fallback)
        => values.TryGetValue(key, out var value) ? value : fallback;
}
