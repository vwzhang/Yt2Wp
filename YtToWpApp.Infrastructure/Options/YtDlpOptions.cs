namespace YtToWpApp.Infrastructure.Options;

public sealed class YtDlpOptions
{
    public string ExecutablePath { get; set; } = "tools/yt-dlp/yt-dlp";
    public int PollingIntervalMinutes { get; set; } = 20;
    public int DelayBetweenChannelsSeconds { get; set; } = 5;
    public string AudioOutputBasePath { get; set; } = "/data/mp3";
    public string AudioQuality { get; set; } = "32K";
    public int PlaylistEnd { get; set; } = 10;
    public bool AutoInstallLatestBinary { get; set; } = true;
}
