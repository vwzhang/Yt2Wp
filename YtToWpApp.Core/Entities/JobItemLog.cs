namespace YtToWpApp.Core.Entities;

public enum JobItemAction
{
    PollChannel = 0,
    DiscoverVideo = 1,
    SkipVideo = 2,
    DownloadAudio = 3,
    PublishPost = 4
}

public enum JobItemStatus
{
    Succeeded = 0,
    Failed = 1,
    Skipped = 2
}

public class JobItemLog
{
    public Guid Id { get; set; }
    public Guid JobRunId { get; set; }
    public JobRun JobRun { get; set; } = default!;
    public Guid? ChannelId { get; set; }
    public Guid? VideoItemId { get; set; }
    public JobItemAction Action { get; set; }
    public JobItemStatus Status { get; set; }
    public string? ErrorCode { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
