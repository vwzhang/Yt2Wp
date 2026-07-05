namespace YtToWpApp.Infrastructure.Services;

public sealed record YtDlpVideoMetadata(
    string VideoId,
    string Title,
    string? Description,
    DateTimeOffset PublishedAt,
    int? DurationSeconds,
    string Url,
    bool IsLive,
    bool WasLive,
    bool IsShort);
