namespace YtToWpApp.Core.Entities;

public enum VideoStatus
{
    Discovered = 0,
    Skipped = 1,
    Downloading = 2,
    Downloaded = 3,
    Publishing = 4,
    Published = 5,
    Failed = 6
}

public enum SkipReason
{
    None = 0,
    Short = 1,
    Live = 2,
    ChannelFilter = 3
}

public class VideoItem
{
    public Guid Id { get; set; }
    public Guid ChannelId { get; set; }
    public Channel Channel { get; set; } = default!;

    public string YoutubeVideoId { get; set; } = default!;
    public string Title { get; set; } = default!;
    public string? Description { get; set; }
    public DateTimeOffset PublishedAt { get; set; }
    public int? DurationSeconds { get; set; }

    public VideoStatus Status { get; set; } = VideoStatus.Discovered;
    public SkipReason SkipReason { get; set; } = SkipReason.None;

    public string? LocalMp3Path { get; set; }
    public int? WordPressPostId { get; set; }
    public int? WordPressMediaId { get; set; }
    public string? WordPressPostUrl { get; set; }
    public DateTimeOffset? PublishedToWordPressAt { get; set; }

    public string? ErrorMessage { get; set; }
    public int RetryCount { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
