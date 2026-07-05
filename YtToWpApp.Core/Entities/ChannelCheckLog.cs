namespace YtToWpApp.Core.Entities;

public class ChannelCheckLog
{
    public Guid Id { get; set; }
    public Guid ChannelId { get; set; }
    public DateTimeOffset CheckedAt { get; set; } = DateTimeOffset.UtcNow;
    public int NewVideosFound { get; set; }
    public bool Success { get; set; }
    public string? ErrorMessage { get; set; }
}
