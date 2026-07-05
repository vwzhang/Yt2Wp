using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using YtToWpApp.Core.Entities;
using YtToWpApp.Infrastructure.Options;

namespace YtToWpApp.Infrastructure.Services;

public sealed class WordPressClient(HttpClient httpClient, IAppSettingsService appSettings) : IWordPressClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<WordPressPublishResult> PublishAsync(VideoItem video, CancellationToken cancellationToken = default)
    {
        var options = await appSettings.GetWordPressOptionsAsync(cancellationToken);
        if (!options.IsConfigured)
        {
            throw new InvalidOperationException("WordPress settings are not configured.");
        }

        if (string.IsNullOrWhiteSpace(video.LocalMp3Path) || !File.Exists(video.LocalMp3Path))
        {
            throw new FileNotFoundException("The downloaded MP3 file was not found.", video.LocalMp3Path);
        }

        ConfigureClient(options);
        var media = await UploadMediaAsync(video, cancellationToken);
        var post = await CreatePostAsync(video, media.SourceUrl, cancellationToken);
        return new WordPressPublishResult(post.Id, media.Id, post.Link);
    }

    private async Task<MediaResponse> UploadMediaAsync(VideoItem video, CancellationToken cancellationToken)
    {
        await using var stream = File.OpenRead(video.LocalMp3Path!);
        using var content = new StreamContent(stream);
        content.Headers.ContentType = new MediaTypeHeaderValue("audio/mpeg");
        content.Headers.ContentDisposition = new ContentDispositionHeaderValue("attachment")
        {
            FileNameStar = Path.GetFileName(video.LocalMp3Path)
        };

        using var response = await httpClient.PostAsync("wp-json/wp/v2/media", content, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"WordPress media upload failed ({(int)response.StatusCode}): {body}");
        }

        return JsonSerializer.Deserialize<MediaResponse>(body, JsonOptions)
            ?? throw new InvalidOperationException("WordPress media upload returned an empty response.");
    }

    private async Task<PostResponse> CreatePostAsync(VideoItem video, string mediaSourceUrl, CancellationToken cancellationToken)
    {
        var youtubeUrl = $"https://www.youtube.com/watch?v={video.YoutubeVideoId}";
        var payload = new
        {
            title = GetPostTitle(video),
            status = "publish",
            content = $"""
                <p><audio controls src="{Html(mediaSourceUrl)}"></audio></p>
                <p><a href="{Html(youtubeUrl)}">Original YouTube video</a></p>
                """
        };

        using var content = new StringContent(JsonSerializer.Serialize(payload, JsonOptions), Encoding.UTF8, "application/json");
        using var response = await httpClient.PostAsync("wp-json/wp/v2/posts", content, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"WordPress post creation failed ({(int)response.StatusCode}): {body}");
        }

        return JsonSerializer.Deserialize<PostResponse>(body, JsonOptions)
            ?? throw new InvalidOperationException("WordPress post creation returned an empty response.");
    }

    private void ConfigureClient(WordPressOptions options)
    {
        httpClient.BaseAddress = new Uri(options.SiteUrl.TrimEnd('/') + "/");
        var token = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{options.Username}:{options.ApplicationPassword}"));
        httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", token);
    }

    private static string Html(string value)
        => value.Replace("&", "&amp;", StringComparison.Ordinal)
            .Replace("\"", "&quot;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal);

    private static string GetPostTitle(VideoItem video)
    {
        var nickname = video.Channel.Nickname;
        var sourceName = string.IsNullOrWhiteSpace(video.Description) ? video.Title : video.Description.Trim();
        return string.IsNullOrWhiteSpace(nickname)
            ? sourceName
            : $"{nickname.Trim()}: {sourceName}";
    }

    private sealed record MediaResponse(int Id, [property: JsonPropertyName("source_url")] string SourceUrl);
    private sealed record PostResponse(int Id, string Link);
}
