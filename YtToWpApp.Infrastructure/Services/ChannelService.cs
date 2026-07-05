using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using YtToWpApp.Core.Entities;
using YtToWpApp.Infrastructure.Options;

namespace YtToWpApp.Infrastructure.Services;

public sealed class ChannelService(
    AppDbContext dbContext,
    IYtDlpService ytDlpService,
    IWordPressClient wordPressClient,
    IOptions<YtDlpOptions> ytDlpOptions,
    ILogger<ChannelService> logger) : IChannelService
{
    private readonly YtDlpOptions _ytDlpOptions = ytDlpOptions.Value;

    public async Task<IReadOnlyList<Channel>> GetChannelsAsync(CancellationToken cancellationToken = default)
    {
        return await dbContext.Channels
            .AsNoTracking()
            .OrderBy(c => c.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<Channel?> GetChannelAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await dbContext.Channels
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
    }

    public async Task<Channel> SaveChannelAsync(ChannelInput input, CancellationToken cancellationToken = default)
    {
        var youtubeHandle = GetYoutubeHandle(input);
        var youtubeChannelId = string.IsNullOrWhiteSpace(input.YoutubeChannelId) ? null : input.YoutubeChannelId.Trim();
        var channelUrl = GetChannelUrl(input, youtubeHandle, youtubeChannelId);
        var channelName = string.IsNullOrWhiteSpace(input.Name) ? youtubeHandle.TrimStart('@') : input.Name.Trim();
        var nickname = string.IsNullOrWhiteSpace(input.Nickname) ? null : input.Nickname.Trim();
        var excludedTitleKeywords = NormalizeKeywordList(input.ExcludedTitleKeywords);

        var channel = input.Id.HasValue
            ? await dbContext.Channels.FirstOrDefaultAsync(c => c.Id == input.Id.Value, cancellationToken)
            : await dbContext.Channels.FirstOrDefaultAsync(c => c.YoutubeHandle == youtubeHandle, cancellationToken);

        if (channel is null)
        {
            channel = new Channel
            {
                Id = Guid.NewGuid(),
                YoutubeHandle = youtubeHandle,
                YoutubeChannelId = youtubeChannelId,
                ChannelUrl = channelUrl,
                Name = channelName,
                Nickname = nickname,
                ExcludedTitleKeywords = excludedTitleKeywords,
                Enabled = input.Enabled,
                SanitizedFolderName = Sanitize(channelName),
                CreatedAt = DateTimeOffset.UtcNow
            };
            dbContext.Channels.Add(channel);
        }
        else
        {
            channel.YoutubeHandle = youtubeHandle;
            channel.YoutubeChannelId = youtubeChannelId;
            channel.ChannelUrl = channelUrl;
            channel.Name = channelName;
            channel.Nickname = nickname;
            channel.ExcludedTitleKeywords = excludedTitleKeywords;
            channel.Enabled = input.Enabled;
            channel.SanitizedFolderName = Sanitize(channelName);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return channel;
    }

    public async Task DeleteChannelAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var channel = await dbContext.Channels.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (channel is null)
        {
            return;
        }

        dbContext.Channels.Remove(channel);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<VideoItem>> GetVideosAsync(int take = 100, CancellationToken cancellationToken = default)
    {
        return await dbContext.Videos
            .AsNoTracking()
            .Include(v => v.Channel)
            .OrderByDescending(v => v.CreatedAt)
            .Take(take)
            .ToListAsync(cancellationToken);
    }

    public async Task<int> ProcessChannelsAsync(CancellationToken cancellationToken = default)
    {
        var channels = await dbContext.Channels
            .Where(c => c.Enabled)
            .OrderBy(c => c.Name)
            .ToListAsync(cancellationToken);

        if (channels.Count == 0)
        {
            return 0;
        }

        var jobRun = CreateJobRun(JobType.PollChannels, channels.Count);
        dbContext.JobRuns.Add(jobRun);
        await dbContext.SaveChangesAsync(cancellationToken);

        var processed = 0;
        foreach (var channel in channels)
        {
            try
            {
                var uploads = await ytDlpService.GetRecentUploadsAsync(channel, cancellationToken);
                var ids = uploads.Select(v => v.VideoId).ToArray();
                var existingIds = await dbContext.Videos
                    .Where(v => ids.Contains(v.YoutubeVideoId))
                    .Select(v => v.YoutubeVideoId)
                    .ToHashSetAsync(cancellationToken);
                var filterTerms = GetFilterTerms(channel.ExcludedTitleKeywords);

                foreach (var upload in uploads.Where(v => !existingIds.Contains(v.VideoId)))
                {
                    var isFiltered = MatchesFilter(upload.Title, upload.Description, filterTerms);
                    var video = new VideoItem
                    {
                        Id = Guid.NewGuid(),
                        ChannelId = channel.Id,
                        YoutubeVideoId = upload.VideoId,
                        Title = upload.Title,
                        Description = upload.Description,
                        PublishedAt = upload.PublishedAt,
                        DurationSeconds = upload.DurationSeconds,
                        Status = isFiltered || upload.IsShort || upload.IsLive || upload.WasLive ? VideoStatus.Skipped : VideoStatus.Discovered,
                        SkipReason = isFiltered
                            ? SkipReason.ChannelFilter
                            : upload.IsShort
                                ? SkipReason.Short
                                : upload.IsLive || upload.WasLive
                                    ? SkipReason.Live
                                    : SkipReason.None,
                        CreatedAt = DateTimeOffset.UtcNow,
                        UpdatedAt = DateTimeOffset.UtcNow
                    };

                    dbContext.Videos.Add(video);
                    dbContext.JobItemLogs.Add(new JobItemLog
                    {
                        Id = Guid.NewGuid(),
                        JobRunId = jobRun.Id,
                        ChannelId = channel.Id,
                        VideoItemId = video.Id,
                        Action = video.Status == VideoStatus.Skipped ? JobItemAction.SkipVideo : JobItemAction.DiscoverVideo,
                        Status = video.Status == VideoStatus.Skipped ? JobItemStatus.Skipped : JobItemStatus.Succeeded,
                        ErrorCode = video.Status == VideoStatus.Skipped ? video.SkipReason.ToString() : null,
                        CreatedAt = DateTimeOffset.UtcNow
                    });

                    if (video.Status == VideoStatus.Skipped)
                    {
                        jobRun.ItemsSkipped++;
                    }
                    else
                    {
                        jobRun.ItemsSucceeded++;
                    }
                }

                channel.LastCheckedAt = DateTimeOffset.UtcNow;
                channel.LastSuccessfulCheckedAt = channel.LastCheckedAt;
                channel.LastCheckStatus = JobItemStatus.Succeeded;
                channel.LastCheckErrorMessage = null;
                dbContext.JobItemLogs.Add(new JobItemLog
                {
                    Id = Guid.NewGuid(),
                    JobRunId = jobRun.Id,
                    ChannelId = channel.Id,
                    Action = JobItemAction.PollChannel,
                    Status = JobItemStatus.Succeeded,
                    CreatedAt = DateTimeOffset.UtcNow
                });
                jobRun.ItemsSucceeded++;
                processed++;
            }
            catch (Exception ex)
            {
                channel.LastCheckedAt = DateTimeOffset.UtcNow;
                channel.LastCheckStatus = JobItemStatus.Failed;
                channel.LastCheckErrorMessage = ShortError(ex);
                dbContext.JobItemLogs.Add(new JobItemLog
                {
                    Id = Guid.NewGuid(),
                    JobRunId = jobRun.Id,
                    ChannelId = channel.Id,
                    Action = JobItemAction.PollChannel,
                    Status = JobItemStatus.Failed,
                    ErrorCode = ex.GetType().Name,
                    ErrorMessage = ShortError(ex),
                    CreatedAt = DateTimeOffset.UtcNow
                });
                jobRun.ItemsFailed++;
                logger.LogError(ex, "Failed to poll YouTube channel {Channel}", channel.Name);
            }

            await dbContext.SaveChangesAsync(cancellationToken);

            if (_ytDlpOptions.DelayBetweenChannelsSeconds > 0 && channel != channels.Last())
            {
                await Task.Delay(TimeSpan.FromSeconds(_ytDlpOptions.DelayBetweenChannelsSeconds), cancellationToken);
            }
        }

        FinishJobRun(jobRun);
        await dbContext.SaveChangesAsync(cancellationToken);
        return processed;
    }

    public async Task<int> ProcessDiscoveredVideosAsync(CancellationToken cancellationToken = default)
    {
        var videos = await dbContext.Videos
            .Include(v => v.Channel)
            .Where(v => v.Status == VideoStatus.Discovered)
            .OrderBy(v => v.CreatedAt)
            .Take(5)
            .ToListAsync(cancellationToken);

        if (videos.Count == 0)
        {
            return 0;
        }

        var jobRun = CreateJobRun(JobType.ExtractAudio, videos.Count);
        dbContext.JobRuns.Add(jobRun);
        await dbContext.SaveChangesAsync(cancellationToken);

        var processed = 0;
        foreach (var video in videos)
        {
            video.Status = VideoStatus.Downloading;
            video.UpdatedAt = DateTimeOffset.UtcNow;
            await dbContext.SaveChangesAsync(cancellationToken);

            try
            {
                video.LocalMp3Path = await ytDlpService.DownloadAudioAsync(video, cancellationToken);
                video.Status = VideoStatus.Downloaded;
                video.ErrorMessage = null;
                dbContext.JobItemLogs.Add(new JobItemLog
                {
                    Id = Guid.NewGuid(),
                    JobRunId = jobRun.Id,
                    ChannelId = video.ChannelId,
                    VideoItemId = video.Id,
                    Action = JobItemAction.DownloadAudio,
                    Status = JobItemStatus.Succeeded,
                    CreatedAt = DateTimeOffset.UtcNow
                });
                jobRun.ItemsSucceeded++;
                processed++;
            }
            catch (Exception ex)
            {
                video.Status = VideoStatus.Failed;
                video.ErrorMessage = ShortError(ex);
                video.RetryCount++;
                dbContext.JobItemLogs.Add(new JobItemLog
                {
                    Id = Guid.NewGuid(),
                    JobRunId = jobRun.Id,
                    ChannelId = video.ChannelId,
                    VideoItemId = video.Id,
                    Action = JobItemAction.DownloadAudio,
                    Status = JobItemStatus.Failed,
                    ErrorCode = ex.GetType().Name,
                    ErrorMessage = ShortError(ex),
                    CreatedAt = DateTimeOffset.UtcNow
                });
                jobRun.ItemsFailed++;
                logger.LogError(ex, "Failed to download audio for {VideoId}", video.YoutubeVideoId);
            }

            video.UpdatedAt = DateTimeOffset.UtcNow;
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        FinishJobRun(jobRun);
        await dbContext.SaveChangesAsync(cancellationToken);
        return processed;
    }

    public async Task<int> ProcessDownloadedVideosAsync(CancellationToken cancellationToken = default)
    {
        var videos = await dbContext.Videos
            .Include(v => v.Channel)
            .Where(v => v.Status == VideoStatus.Downloaded)
            .OrderBy(v => v.CreatedAt)
            .Take(5)
            .ToListAsync(cancellationToken);

        if (videos.Count == 0)
        {
            return 0;
        }

        var jobRun = CreateJobRun(JobType.PublishToWordPress, videos.Count);
        dbContext.JobRuns.Add(jobRun);
        await dbContext.SaveChangesAsync(cancellationToken);

        var processed = 0;
        foreach (var video in videos)
        {
            video.Status = VideoStatus.Publishing;
            video.UpdatedAt = DateTimeOffset.UtcNow;
            await dbContext.SaveChangesAsync(cancellationToken);

            try
            {
                var result = await wordPressClient.PublishAsync(video, cancellationToken);
                video.WordPressPostId = result.PostId;
                video.WordPressMediaId = result.MediaId;
                video.WordPressPostUrl = result.PostUrl;
                video.PublishedToWordPressAt = DateTimeOffset.UtcNow;
                video.Status = VideoStatus.Published;
                video.ErrorMessage = null;
                dbContext.JobItemLogs.Add(new JobItemLog
                {
                    Id = Guid.NewGuid(),
                    JobRunId = jobRun.Id,
                    ChannelId = video.ChannelId,
                    VideoItemId = video.Id,
                    Action = JobItemAction.PublishPost,
                    Status = JobItemStatus.Succeeded,
                    CreatedAt = DateTimeOffset.UtcNow
                });
                jobRun.ItemsSucceeded++;
                processed++;
            }
            catch (Exception ex)
            {
                video.Status = VideoStatus.Failed;
                video.ErrorMessage = ShortError(ex);
                video.RetryCount++;
                dbContext.JobItemLogs.Add(new JobItemLog
                {
                    Id = Guid.NewGuid(),
                    JobRunId = jobRun.Id,
                    ChannelId = video.ChannelId,
                    VideoItemId = video.Id,
                    Action = JobItemAction.PublishPost,
                    Status = JobItemStatus.Failed,
                    ErrorCode = ex.GetType().Name,
                    ErrorMessage = ShortError(ex),
                    CreatedAt = DateTimeOffset.UtcNow
                });
                jobRun.ItemsFailed++;
                logger.LogError(ex, "Failed to publish {VideoId} to WordPress", video.YoutubeVideoId);
            }

            video.UpdatedAt = DateTimeOffset.UtcNow;
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        FinishJobRun(jobRun);
        await dbContext.SaveChangesAsync(cancellationToken);
        return processed;
    }

    public async Task RetryVideoAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var video = await dbContext.Videos.FirstOrDefaultAsync(v => v.Id == id, cancellationToken);
        if (video is null || IsFinalStatus(video.Status))
        {
            return;
        }

        ResetVideoForRetry(video);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteVideoAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var video = await dbContext.Videos.FirstOrDefaultAsync(v => v.Id == id, cancellationToken);
        if (video is null || IsFinalStatus(video.Status))
        {
            return;
        }

        dbContext.Videos.Remove(video);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<int> RetryUnfinishedVideosAsync(CancellationToken cancellationToken = default)
    {
        var videos = await dbContext.Videos
            .Where(v => v.Status != VideoStatus.Published && v.Status != VideoStatus.Skipped)
            .ToListAsync(cancellationToken);

        if (videos.Count == 0)
        {
            return 0;
        }

        foreach (var video in videos)
        {
            ResetVideoForRetry(video);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return videos.Count;
    }

    private static string Sanitize(string input)
    {
        var value = string.Concat(input.Select(ch => char.IsLetterOrDigit(ch) || ch is '-' or '_' ? ch : '-'));
        value = string.Join('-', value.Split('-', StringSplitOptions.RemoveEmptyEntries));
        return string.IsNullOrWhiteSpace(value) ? "channel" : value.ToLowerInvariant();
    }

    private static string GetYoutubeHandle(ChannelInput input)
    {
        if (!string.IsNullOrWhiteSpace(input.YoutubeHandle))
        {
            return NormalizeHandle(input.YoutubeHandle);
        }

        if (!string.IsNullOrWhiteSpace(input.Handle))
        {
            return NormalizeHandle(input.Handle);
        }

        if (Uri.TryCreate(input.ChannelUrl, UriKind.Absolute, out var uri))
        {
            var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length >= 1 && segments[0].StartsWith('@'))
            {
                return NormalizeHandle(segments[0]);
            }
        }

        throw new InvalidOperationException("Provide a YouTube channel handle or handle URL.");
    }

    private static string GetChannelUrl(ChannelInput input, string youtubeHandle, string? youtubeChannelId)
    {
        if (!string.IsNullOrWhiteSpace(input.ChannelUrl))
        {
            return input.ChannelUrl.Trim();
        }

        if (!string.IsNullOrWhiteSpace(youtubeHandle))
        {
            return $"https://www.youtube.com/{youtubeHandle}";
        }

        return $"https://www.youtube.com/channel/{youtubeChannelId}";
    }

    private static string NormalizeHandle(string handle)
        => "@" + handle.Trim().TrimStart('@').ToLowerInvariant();

    private static JobRun CreateJobRun(JobType jobType, int itemsTotal)
    {
        var now = DateTimeOffset.UtcNow;
        return new JobRun
        {
            Id = Guid.NewGuid(),
            JobType = jobType,
            Status = JobRunStatus.Started,
            StartedAt = now,
            ItemsTotal = itemsTotal,
            CreatedAt = now
        };
    }

    private static void FinishJobRun(JobRun jobRun)
    {
        var finishedAt = DateTimeOffset.UtcNow;
        jobRun.FinishedAt = finishedAt;
        jobRun.DurationMs = (int)Math.Min(int.MaxValue, (finishedAt - jobRun.StartedAt).TotalMilliseconds);

        if (jobRun.ItemsFailed > 0 && jobRun.ItemsSucceeded > 0)
        {
            jobRun.Status = JobRunStatus.PartiallySucceeded;
        }
        else if (jobRun.ItemsFailed > 0)
        {
            jobRun.Status = JobRunStatus.Failed;
            jobRun.ErrorCode ??= "ItemFailed";
        }
        else
        {
            jobRun.Status = JobRunStatus.Succeeded;
        }

        jobRun.ItemsTotal = Math.Max(jobRun.ItemsTotal, jobRun.ItemsSucceeded + jobRun.ItemsFailed + jobRun.ItemsSkipped);
    }

    private static string ShortError(Exception ex)
    {
        const int maxLength = 500;
        var message = ex.Message.Trim();
        return message.Length <= maxLength ? message : message[..maxLength];
    }

    private static string NormalizeKeywordList(string? keywords)
    {
        if (string.IsNullOrWhiteSpace(keywords))
        {
            return string.Empty;
        }

        var parts = GetFilterTerms(keywords);
        return string.Join(Environment.NewLine, parts);
    }

    private static bool IsFinalStatus(VideoStatus status)
        => status is VideoStatus.Published or VideoStatus.Skipped;

    private static void ResetVideoForRetry(VideoItem video)
    {
        video.Status = string.IsNullOrWhiteSpace(video.LocalMp3Path) ? VideoStatus.Discovered : VideoStatus.Downloaded;
        video.ErrorMessage = null;
        video.RetryCount++;
        video.UpdatedAt = DateTimeOffset.UtcNow;
    }

    private static List<string> GetFilterTerms(string? keywords)
    {
        if (string.IsNullOrWhiteSpace(keywords))
        {
            return [];
        }

        return keywords
            .Split(['\r', '\n', ',', ';', '|'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(term => !string.IsNullOrWhiteSpace(term))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static bool MatchesFilter(string title, string? description, IReadOnlyList<string> filterTerms)
    {
        if (filterTerms.Count == 0)
        {
            return false;
        }

        foreach (var term in filterTerms)
        {
            if (title.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrWhiteSpace(description) && description.Contains(term, StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }
        }

        return false;
    }
}
