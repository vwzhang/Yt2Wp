namespace YtToWpApp.Infrastructure.Options;

public sealed class AdminSeedOptions
{
    public string Email { get; set; } = "admin@local";
    public string Password { get; set; } = "ChangeMe123!";
    public string DisplayName { get; set; } = "Administrator";
}
