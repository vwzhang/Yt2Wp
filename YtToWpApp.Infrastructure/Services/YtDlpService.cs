using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using YtToWpApp.Core.Entities;
using YtToWpApp.Infrastructure.Options;

namespace YtToWpApp.Infrastructure.Services;

public sealed class YtDlpService(
    IHostEnvironment environment,
    IOptions<YtDlpOptions> options,
    ILogger<YtDlpService> logger) : IYtDlpService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly YtDlpOptions _options = options.Value;
    private readonly string _resolvedExecutablePath = ResolveExecutablePath(environment, options.Value.ExecutablePath);

    public async Task<IReadOnlyList<YtDlpVideoMetadata>> GetRecentUploadsAsync(Channel channel, CancellationToken cancellationToken = default)
    {
        var channelUrl = GetUploadsUrl(channel);
        var result = await RunAsync([
            "--flat-playlist",
            "--dump-json",
            "--playlist-end",
            Math.Max(1, _options.PlaylistEnd).ToString(CultureInfo.InvariantCulture),
            channelUrl
        ], cancellationToken);

        var videos = new List<YtDlpVideoMetadata>();
        foreach (var line in result.StdOut.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            using var document = JsonDocument.Parse(line);
            var root = document.RootElement;
            var videoId = GetString(root, "id");
            if (string.IsNullOrWhiteSpace(videoId))
            {
                videoId = GetString(root, "url");
            }

            if (string.IsNullOrWhiteSpace(videoId))
            {
                continue;
            }

            var metadata = MapMetadata(root, videoId);
            if (!metadata.DurationSeconds.HasValue && !metadata.IsLive && !metadata.WasLive)
            {
                metadata = await GetVideoDetailsAsync(metadata, cancellationToken);
            }

            videos.Add(metadata);
        }

        logger.LogInformation("yt-dlp found {Count} candidate uploads for {Channel}", videos.Count, channel.Name);
        return videos;
    }

    public async Task<string> DownloadAudioAsync(VideoItem video, CancellationToken cancellationToken = default)
    {
        var channelFolder = video.Channel.SanitizedFolderName;
        if (string.IsNullOrWhiteSpace(channelFolder))
        {
            channelFolder = Sanitize(video.Channel.Name);
        }

        var destinationFolder = Path.Combine(_options.AudioOutputBasePath, channelFolder);
        Directory.CreateDirectory(destinationFolder);

        var outputTemplate = Path.Combine(destinationFolder, $"{video.YoutubeVideoId}.%(ext)s");
        await RunAsync([
            "-x",
            "--audio-format",
            "mp3",
            "--audio-quality",
            string.IsNullOrWhiteSpace(_options.AudioQuality) ? "32K" : _options.AudioQuality,
            "-o",
            outputTemplate,
            $"https://www.youtube.com/watch?v={video.YoutubeVideoId}"
        ], cancellationToken);

        var expectedPath = Path.Combine(destinationFolder, $"{video.YoutubeVideoId}.mp3");
        if (!File.Exists(expectedPath))
        {
            var fallback = Directory.GetFiles(destinationFolder, "*.mp3")
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .FirstOrDefault();

            if (string.IsNullOrWhiteSpace(fallback))
            {
                throw new InvalidOperationException($"yt-dlp completed but no MP3 file was found in {destinationFolder}.");
            }

            expectedPath = fallback;
        }

        return expectedPath;
    }

    private async Task<YtDlpVideoMetadata> GetVideoDetailsAsync(YtDlpVideoMetadata fallback, CancellationToken cancellationToken)
    {
        try
        {
            var result = await RunAsync([
                "--dump-json",
                "--no-playlist",
                $"https://www.youtube.com/watch?v={fallback.VideoId}"
            ], cancellationToken);

            var line = result.StdOut.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault();
            if (string.IsNullOrWhiteSpace(line))
            {
                return fallback;
            }

            using var document = JsonDocument.Parse(line);
            return MapMetadata(document.RootElement, fallback.VideoId);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not fetch detailed yt-dlp metadata for {VideoId}", fallback.VideoId);
            return fallback;
        }
    }

    private static YtDlpVideoMetadata MapMetadata(JsonElement root, string fallbackVideoId)
    {
        var videoId = GetString(root, "id");
        if (string.IsNullOrWhiteSpace(videoId))
        {
            videoId = fallbackVideoId;
        }

        var title = GetString(root, "title");
        if (string.IsNullOrWhiteSpace(title))
        {
            title = videoId;
        }

        var description = GetString(root, "description");

        var url = GetString(root, "webpage_url");
        if (string.IsNullOrWhiteSpace(url))
        {
            url = GetString(root, "url");
        }

        if (string.IsNullOrWhiteSpace(url) || !url.StartsWith("http", StringComparison.OrdinalIgnoreCase))
        {
            url = $"https://www.youtube.com/watch?v={videoId}";
        }

        var duration = GetInt(root, "duration");
        var isLive = GetBool(root, "is_live") || GetString(root, "live_status").Equals("is_live", StringComparison.OrdinalIgnoreCase);
        var wasLive = GetBool(root, "was_live") || GetString(root, "live_status").Equals("was_live", StringComparison.OrdinalIgnoreCase);
        var isShort = duration is <= 60 || url.Contains("/shorts/", StringComparison.OrdinalIgnoreCase);

        return new YtDlpVideoMetadata(videoId, title, description, GetPublishedAt(root), duration, url, isLive, wasLive, isShort);
    }

    private async Task<ProcessResult> RunAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        var attemptCount = 0;
        Exception? lastError = null;
        foreach (var startInfo in BuildStartInfos(arguments))
        {
            attemptCount++;
            try
            {
                using var process = Process.Start(startInfo) ?? throw new InvalidOperationException($"Could not start {startInfo.FileName}.");
                var stdout = new StringBuilder();
                var stderr = new StringBuilder();

                process.OutputDataReceived += (_, e) =>
                {
                    if (e.Data is not null)
                    {
                        stdout.AppendLine(e.Data);
                    }
                };
                process.ErrorDataReceived += (_, e) =>
                {
                    if (e.Data is not null)
                    {
                        stderr.AppendLine(e.Data);
                    }
                };

                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                await process.WaitForExitAsync(cancellationToken);

                var result = new ProcessResult(process.ExitCode, stdout.ToString(), stderr.ToString());
                if (result.ExitCode != 0)
                {
                    throw new InvalidOperationException($"{startInfo.FileName} failed with exit code {result.ExitCode}: {result.StdErr}");
                }

                return result;
            }
            catch (Exception ex)
            {
                lastError = ex;
                logger.LogWarning(ex, "yt-dlp command attempt {Attempt} failed for {Executable}", attemptCount, startInfo.FileName);
            }
        }

        throw new InvalidOperationException("Could not start yt-dlp using the configured executable or a Python module fallback.", lastError);
    }

    private IEnumerable<ProcessStartInfo> BuildStartInfos(IReadOnlyList<string> arguments)
    {
        foreach (var candidate in BuildCandidateCommands())
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = candidate.FileName,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false
            };

            foreach (var prefixArgument in candidate.PrefixArguments)
            {
                startInfo.ArgumentList.Add(prefixArgument);
            }

            foreach (var argument in arguments)
            {
                startInfo.ArgumentList.Add(argument);
            }

            yield return startInfo;
        }
    }

    private IEnumerable<CommandCandidate> BuildCandidateCommands()
    {
        if (!string.IsNullOrWhiteSpace(_resolvedExecutablePath))
        {
            yield return new CommandCandidate(_resolvedExecutablePath, Array.Empty<string>());
        }

        yield return new CommandCandidate("python3", ["-m", "yt_dlp"]);
        yield return new CommandCandidate("python", ["-m", "yt_dlp"]);
    }

    private static DateTimeOffset GetPublishedAt(JsonElement root)
    {
        var timestamp = GetLong(root, "timestamp");
        if (timestamp.HasValue)
        {
            return DateTimeOffset.FromUnixTimeSeconds(timestamp.Value);
        }

        var uploadDate = GetString(root, "upload_date");
        if (DateTimeOffset.TryParseExact(uploadDate, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed))
        {
            return parsed;
        }

        return DateTimeOffset.UtcNow;
    }

    private static string GetUploadsUrl(Channel channel)
    {
        if (!string.IsNullOrWhiteSpace(channel.ChannelUrl))
        {
            return channel.ChannelUrl.Trim().TrimEnd('/') + "/videos";
        }

        if (!string.IsNullOrWhiteSpace(channel.YoutubeChannelId))
        {
            return $"https://www.youtube.com/channel/{channel.YoutubeChannelId}/videos";
        }

        return $"https://www.youtube.com/{channel.YoutubeHandle}/videos";
    }

    private static string Sanitize(string input)
    {
        var value = string.Concat(input.Select(ch => char.IsLetterOrDigit(ch) || ch is '-' or '_' ? ch : '-'));
        value = string.Join('-', value.Split('-', StringSplitOptions.RemoveEmptyEntries));
        return string.IsNullOrWhiteSpace(value) ? "channel" : value.ToLowerInvariant();
    }

    private static string GetString(JsonElement element, string name)
        => element.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.String
            ? property.GetString() ?? string.Empty
            : string.Empty;

    private static bool GetBool(JsonElement element, string name)
        => element.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.True;

    private static int? GetInt(JsonElement element, string name)
        => element.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.Number && property.TryGetInt32(out var value) ? value : null;

    private static long? GetLong(JsonElement element, string name)
        => element.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.Number && property.TryGetInt64(out var value) ? value : null;

    private static string ResolveExecutablePath(IHostEnvironment environment, string executablePath)
    {
        if (Path.IsPathRooted(executablePath))
        {
            return executablePath;
        }

        return Path.GetFullPath(Path.Combine(environment.ContentRootPath, executablePath));
    }

    private sealed record CommandCandidate(string FileName, IReadOnlyList<string> PrefixArguments);
    private sealed record ProcessResult(int ExitCode, string StdOut, string StdErr);
}
