using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace YtToWpApp.Infrastructure.Services;

public sealed partial class YouTubeChannelMetadataService(HttpClient httpClient) : IYouTubeChannelMetadataService
{
    public async Task<YouTubeChannelMetadata?> GetByHandleAsync(string handle, CancellationToken cancellationToken = default)
    {
        var normalizedHandle = NormalizeHandle(handle);
        if (string.IsNullOrWhiteSpace(normalizedHandle))
        {
            return null;
        }

        using var response = await httpClient.GetAsync($"https://www.youtube.com/@{normalizedHandle}", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        var html = await response.Content.ReadAsStringAsync(cancellationToken);
        var title = TryReadJsonString(ChannelMetadataTitleRegex().Match(html))
            ?? TryReadPageTitle(html);
        var description = TryReadJsonString(ChannelMetadataDescriptionRegex().Match(html));
        var channelId = TryReadJsonString(ChannelIdRegex().Match(html));

        return string.IsNullOrWhiteSpace(title) ? null : new YouTubeChannelMetadata(title, description, channelId);
    }

    private static string NormalizeHandle(string handle)
        => handle.Trim().TrimStart('@');

    private static string? TryReadJsonString(Match match)
    {
        if (!match.Success)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<string>($"\"{match.Groups["value"].Value}\"");
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? TryReadPageTitle(string html)
    {
        var match = PageTitleRegex().Match(html);
        if (!match.Success)
        {
            return null;
        }

        var title = WebUtility.HtmlDecode(match.Groups["value"].Value).Trim();
        const string suffix = " - YouTube";
        return title.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)
            ? title[..^suffix.Length]
            : title;
    }

    [GeneratedRegex("\\\"channelMetadataRenderer\\\"\\s*:\\s*\\{.*?\\\"title\\\"\\s*:\\s*\\\"(?<value>(?:\\\\.|[^\\\"])*)\\\"", RegexOptions.Singleline)]
    private static partial Regex ChannelMetadataTitleRegex();

    [GeneratedRegex("\\\"channelMetadataRenderer\\\"\\s*:\\s*\\{.*?\\\"description\\\"\\s*:\\s*\\\"(?<value>(?:\\\\.|[^\\\"])*)\\\"", RegexOptions.Singleline)]
    private static partial Regex ChannelMetadataDescriptionRegex();

    [GeneratedRegex("\\\"browseId\\\"\\s*:\\s*\\\"(?<value>UC[A-Za-z0-9_-]+)\\\"")]
    private static partial Regex ChannelIdRegex();

    [GeneratedRegex("<title>(?<value>[^<]+)</title>", RegexOptions.IgnoreCase)]
    private static partial Regex PageTitleRegex();
}
