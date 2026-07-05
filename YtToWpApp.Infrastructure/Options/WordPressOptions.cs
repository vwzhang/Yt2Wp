namespace YtToWpApp.Infrastructure.Options;

public sealed class WordPressOptions
{
    public string SiteUrl { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string ApplicationPassword { get; set; } = string.Empty;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(SiteUrl)
        && !string.IsNullOrWhiteSpace(Username)
        && !string.IsNullOrWhiteSpace(ApplicationPassword)
        && !ApplicationPassword.Equals("CHANGE_ME", StringComparison.OrdinalIgnoreCase);
}
