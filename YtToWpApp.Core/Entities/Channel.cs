namespace YtToWpApp.Core.Entities;

public class Channel
{
    public Guid Id { get; set; }
    public string YoutubeHandle { get; set; } = default!;
    public string? YoutubeChannelId { get; set; }
    public string ChannelUrl { get; set; } = default!;
    public string Name { get; set; } = default!;
    public string? Nickname { get; set; }
    public string? ExcludedTitleKeywords { get; set; }
    public string? SanitizedFolderName { get; set; }
    public bool Enabled { get; set; } = true;
    public DateTimeOffset? LastCheckedAt { get; set; }
    public DateTimeOffset? LastSuccessfulCheckedAt { get; set; }
    public JobItemStatus? LastCheckStatus { get; set; }
    public string? LastCheckErrorMessage { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<VideoItem> Videos { get; set; } = new List<VideoItem>();
}
