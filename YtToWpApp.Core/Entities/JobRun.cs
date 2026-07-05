namespace YtToWpApp.Core.Entities;

public enum JobType
{
    PollChannels = 0,
    ExtractAudio = 1,
    PublishToWordPress = 2
}

public enum JobRunStatus
{
    Started = 0,
    Succeeded = 1,
    Failed = 2,
    PartiallySucceeded = 3
}

public class JobRun
{
    public Guid Id { get; set; }
    public JobType JobType { get; set; }
    public JobRunStatus Status { get; set; } = JobRunStatus.Started;
    public DateTimeOffset StartedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? FinishedAt { get; set; }
    public int? DurationMs { get; set; }
    public int ItemsTotal { get; set; }
    public int ItemsSucceeded { get; set; }
    public int ItemsFailed { get; set; }
    public int ItemsSkipped { get; set; }
    public string? ErrorCode { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<JobItemLog> Items { get; set; } = new List<JobItemLog>();
}
