# YtToWpApp — Project Brief

## Goal

A self-hosted .NET app that:
1. Monitors a configurable list of YouTube channels for new uploads (excluding Shorts and live streams)
2. Extracts audio to MP3 via yt-dlp, saved into subfolders named after each channel
3. Publishes each MP3 + the original video URL to a WordPress site (standard post + media library attachment via REST API)
4. Provides a Blazor dashboard: channel management, daily post list, job/status view

## Confirmed decisions

| Area | Decision |
|---|---|
| YouTube monitoring | yt-dlp (no API key, richer metadata than RSS) |
| WordPress publishing | Standard post + media library attachment via `wp-json/wp/v2` REST API |
| Architecture | Single ASP.NET Core + Blazor Server monolith (no separate worker process) |
| Channel scale | 10–50 channels |
| Deployment target | Existing bare-metal/Linux server |
| Database | PostgreSQL 18, run via Docker |
| .NET version | .NET 10 (SDK 10.0.109) |
| DB admin tool | DBeaver CE (installed via `snap install dbeaver-ce --classic`) |

## Environment (already set up)

- .NET 10 SDK 10.0.109
- VS Code (latest) + should add: C# Dev Kit extension, PostgreSQL extension, Docker extension
- Docker 29.1.3
- PostgreSQL 18 running in Docker:
  ```bash
  docker run -d --name yttowp-pg -e POSTGRES_PASSWORD=devpassword -e POSTGRES_DB=yttowp -p 5432:5432 postgres:18
  ```
- `dotnet-ef` global tool: `dotnet tool install --global dotnet-ef`
- yt-dlp + ffmpeg installed (verify with `yt-dlp --version` / `ffmpeg -version`)
- DBeaver CE installed for DB inspection (connect: host `localhost`, port `5432`, db `yttowp`, user `postgres`, password `devpassword`)
- WordPress target site: needs Application Password generated (WP user profile → Application Passwords), HTTPS required, confirm `wp-json/wp/v2/posts` is reachable and not blocked by a security plugin

## Project structure

```
YtToWpApp/
├── YtToWpApp.Web/            # ASP.NET Core + Blazor Server (startup project, hosts background jobs too)
├── YtToWpApp.Core/           # Domain entities, enums, interfaces
└── YtToWpApp.Infrastructure/ # EF Core, yt-dlp wrapper, WordPress REST client
```

Kept as a monolith: background jobs run as `IHostedService`/Quartz jobs inside `YtToWpApp.Web`. No separate worker process for now.

## NuGet packages

```xml
<PackageReference Include="Microsoft.EntityFrameworkCore.Design" Version="10.0.4" />
<PackageReference Include="Npgsql.EntityFrameworkCore.PostgreSQL" Version="10.0.2" />
<PackageReference Include="Quartz.Extensions.Hosting" Version="3.13.0" />
```

## Domain model

### Channel
```csharp
public class Channel
{
    public Guid Id { get; set; }
    public string YoutubeChannelId { get; set; } = default!; // e.g. UCxxxxxxxx
    public string ChannelUrl { get; set; } = default!;
    public string Name { get; set; } = default!;
    public string? SanitizedFolderName { get; set; } // filesystem-safe, generated on save
    public bool Enabled { get; set; } = true;
    public DateTimeOffset? LastCheckedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<VideoItem> Videos { get; set; } = new List<VideoItem>();
}
```

### VideoItem
```csharp
public enum VideoStatus
{
    Discovered = 0,
    Skipped = 1,      // shorts / live — archived, not processed further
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
    Live = 2
}

public class VideoItem
{
    public Guid Id { get; set; }
    public Guid ChannelId { get; set; }
    public Channel Channel { get; set; } = default!;

    public string YoutubeVideoId { get; set; } = default!; // globally unique, dedup key
    public string Title { get; set; } = default!;
    public DateTimeOffset PublishedAt { get; set; }
    public int? DurationSeconds { get; set; }

    public VideoStatus Status { get; set; } = VideoStatus.Discovered;
    public SkipReason SkipReason { get; set; } = SkipReason.None;

    public string? LocalMp3Path { get; set; }
    public int? WordPressPostId { get; set; }
    public int? WordPressMediaId { get; set; }
    public string? WordPressPostUrl { get; set; }

    public string? ErrorMessage { get; set; }
    public int RetryCount { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
```

### ChannelCheckLog (optional, useful for dashboard/debugging)
```csharp
public class ChannelCheckLog
{
    public Guid Id { get; set; }
    public Guid ChannelId { get; set; }
    public DateTimeOffset CheckedAt { get; set; } = DateTimeOffset.UtcNow;
    public int NewVideosFound { get; set; }
    public bool Success { get; set; }
    public string? ErrorMessage { get; set; }
}
```

## DbContext

```csharp
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Channel> Channels => Set<Channel>();
    public DbSet<VideoItem> Videos => Set<VideoItem>();
    public DbSet<ChannelCheckLog> ChannelCheckLogs => Set<ChannelCheckLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Channel>(e =>
        {
            e.HasIndex(c => c.YoutubeChannelId).IsUnique();
        });

        modelBuilder.Entity<VideoItem>(e =>
        {
            e.HasIndex(v => v.YoutubeVideoId).IsUnique(); // core dedup constraint
            e.HasIndex(v => v.Status); // background jobs scan by status
            e.HasOne(v => v.Channel)
             .WithMany(c => c.Videos)
             .HasForeignKey(v => v.ChannelId);
        });

        modelBuilder.Entity<ChannelCheckLog>(e =>
        {
            e.HasIndex(l => new { l.ChannelId, l.CheckedAt });
        });
    }
}
```

Registration (target PG 18 explicitly so the provider can use `uuidv7()` / `Guid.CreateVersion7()`):

```csharp
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString, npgsql =>
    {
        npgsql.SetPostgresVersion(18, 0);
        npgsql.EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(30), errorCodesToAdd: null);
    }));
```

## appsettings.json skeleton

```json
{
  "ConnectionStrings": {
    "Default": "Host=localhost;Database=yttowp;Username=postgres;Password=devpassword"
  },
  "YtDlp": {
    "ExecutablePath": "yt-dlp",
    "PollingIntervalMinutes": 20,
    "DelayBetweenChannelsSeconds": 5,
    "AudioOutputBasePath": "/data/mp3"
  },
  "WordPress": {
    "SiteUrl": "https://your-site.com",
    "Username": "api-user",
    "ApplicationPassword": "CHANGE_ME"
  }
}
```

## Background jobs (to build, in order)

1. **ChannelPollJob** (every `PollingIntervalMinutes`)
   - For each enabled channel, run:
     ```bash
     yt-dlp --flat-playlist --dump-json --playlist-end 10 "https://www.youtube.com/channel/{channelId}/videos"
     ```
   - Dedup against `YoutubeVideoId` already in DB
   - Filter Shorts (`duration <= 60` or URL contains `/shorts/`) and live (`is_live` / `was_live` fields) — note: flat-playlist mode sometimes omits duration, may need a follow-up non-flat `yt-dlp --dump-json` call on candidates to get accurate duration
   - Insert new videos as `Discovered`, or `Skipped` with reason
   - Sequential polling with `DelayBetweenChannelsSeconds` between channels (avoid rate limiting/blocks) — not concurrent

2. **AudioExtractionJob** (processes `Discovered` records)
   ```bash
   yt-dlp -x --audio-format mp3 --audio-quality 0 \
     -o "{basePath}/{sanitizedChannelName}/%(title)s.%(ext)s" \
     "https://www.youtube.com/watch?v={videoId}"
   ```
   - Update `LocalMp3Path`, set status to `Downloaded`

3. **WordPressPublishJob** (processes `Downloaded` records)
   - `POST /wp-json/wp/v2/media` with the MP3 binary (`Content-Disposition: attachment; filename=...`) → get media id + `source_url`
   - `POST /wp-json/wp/v2/posts` with title, content (`<audio controls src="{media_source_url}">` + link to original YouTube URL), `status: publish`
   - Auth: WordPress Application Passwords (Basic Auth with the generated app password, not the main account password)
   - Save `WordPressPostId`, `WordPressMediaId`, `WordPressPostUrl`, set status to `Published`

## Dashboard pages (Blazor)

1. Channel management — CRUD, enable/disable, "check now" button
2. Daily post list — grouped by date, filter by channel/status, links to WordPress posts
3. Job/log status — pending/processing/failed lists, retry action for failed items
4. Settings — WordPress site URL + Application Password, MP3 storage root path, polling interval

## Open items to revisit as work progresses

- Shorts detection reliability (flat-playlist duration gaps) — may need the two-pass yt-dlp approach noted above
- yt-dlp needs periodic self-updates since YouTube changes break extractors — consider an update mechanism (e.g. `yt-dlp -U` on a schedule, or reinstall via pip periodically)
- Retry/backoff policy for failed downloads or WordPress publish failures
- Whether to keep `ChannelCheckLog` or fold that info into simpler dashboard queries

## Suggested build order

1. Solution + 3 projects, NuGet packages, `AppDbContext`, initial migration against the Dockerized PG 18 instance
2. `ChannelPollJob` + yt-dlp wrapper service
3. `AudioExtractionJob`
4. `WordPressPublishJob` + WordPress REST client
5. Blazor dashboard pages
