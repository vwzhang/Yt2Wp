using System.Net.Http;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using YtToWpApp.Infrastructure.Options;

namespace YtToWpApp.Infrastructure.Services;

public sealed class YtDlpBinaryInstallerService(
    HttpClient httpClient,
    IHostEnvironment environment,
    IOptions<YtDlpOptions> options,
    ILogger<YtDlpBinaryInstallerService> logger)
{
    private static readonly Uri LatestBinaryUri = new("https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp");
    private readonly YtDlpOptions _options = options.Value;

    public async Task<string> EnsureInstalledAsync(CancellationToken cancellationToken = default)
    {
        var executablePath = ResolveExecutablePath();
        if (File.Exists(executablePath))
        {
            if (_options.AutoInstallLatestBinary)
            {
                try
                {
                    await DownloadLatestBinaryAsync(executablePath, cancellationToken);
                    logger.LogInformation("Updated yt-dlp at {Path}", executablePath);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Could not update yt-dlp at {Path}; keeping existing binary", executablePath);
                }
            }

            return executablePath;
        }

        if (!_options.AutoInstallLatestBinary)
        {
            logger.LogInformation("yt-dlp auto-install is disabled; expected executable at {Path}", executablePath);
            return executablePath;
        }

        await DownloadLatestBinaryAsync(executablePath, cancellationToken);
        logger.LogInformation("Downloaded latest yt-dlp to {Path}", executablePath);
        return executablePath;
    }

    private string ResolveExecutablePath()
    {
        if (Path.IsPathRooted(_options.ExecutablePath))
        {
            return _options.ExecutablePath;
        }

        return Path.GetFullPath(Path.Combine(environment.ContentRootPath, _options.ExecutablePath));
    }

    private static void MakeExecutableIfNeeded(string path)
    {
        if (!OperatingSystem.IsLinux() && !OperatingSystem.IsMacOS())
        {
            return;
        }

        var mode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
            UnixFileMode.GroupRead | UnixFileMode.GroupExecute |
            UnixFileMode.OtherRead | UnixFileMode.OtherExecute;
        File.SetUnixFileMode(path, mode);
    }

    private async Task DownloadLatestBinaryAsync(string executablePath, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(executablePath) ?? environment.ContentRootPath);

        using var response = await httpClient.GetStreamAsync(LatestBinaryUri, cancellationToken);
        var tempPath = executablePath + ".download";
        await using (var target = File.Create(tempPath))
        {
            await response.CopyToAsync(target, cancellationToken);
        }

        if (File.Exists(executablePath))
        {
            File.Delete(executablePath);
        }

        File.Move(tempPath, executablePath);
        MakeExecutableIfNeeded(executablePath);
    }
}
