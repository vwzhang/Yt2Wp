using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using YtToWpApp.Core.Entities;

namespace YtToWpApp.Infrastructure;

public class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>(options)
{
    public DbSet<Channel> Channels => Set<Channel>();
    public DbSet<VideoItem> Videos => Set<VideoItem>();
    public DbSet<ChannelCheckLog> ChannelCheckLogs => Set<ChannelCheckLog>();
    public DbSet<JobRun> JobRuns => Set<JobRun>();
    public DbSet<JobItemLog> JobItemLogs => Set<JobItemLog>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<FeatureFlag> FeatureFlags => Set<FeatureFlag>();
    public DbSet<AppSetting> AppSettings => Set<AppSetting>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Channel>(entity =>
        {
            entity.HasIndex(c => c.YoutubeHandle).IsUnique();
            entity.HasIndex(c => c.YoutubeChannelId).IsUnique();
            entity.Property(c => c.YoutubeChannelId).IsRequired(false);
        });

        modelBuilder.Entity<VideoItem>(entity =>
        {
            entity.HasIndex(v => v.YoutubeVideoId).IsUnique();
            entity.HasIndex(v => v.Status);
            entity.HasOne(v => v.Channel)
                .WithMany(c => c.Videos)
                .HasForeignKey(v => v.ChannelId);
        });

        modelBuilder.Entity<ChannelCheckLog>(entity =>
        {
            entity.HasIndex(l => new { l.ChannelId, l.CheckedAt });
        });

        modelBuilder.Entity<JobRun>(entity =>
        {
            entity.HasIndex(j => new { j.JobType, j.StartedAt });
            entity.HasMany(j => j.Items)
                .WithOne(i => i.JobRun)
                .HasForeignKey(i => i.JobRunId);
        });

        modelBuilder.Entity<JobItemLog>(entity =>
        {
            entity.HasIndex(i => new { i.JobRunId, i.Action });
            entity.HasIndex(i => i.ChannelId);
            entity.HasIndex(i => i.VideoItemId);
        });

        modelBuilder.Entity<Permission>(entity =>
        {
            entity.HasIndex(p => p.Key).IsUnique();
        });

        modelBuilder.Entity<RolePermission>(entity =>
        {
            entity.HasKey(rp => new { rp.RoleId, rp.PermissionId });
            entity.HasOne(rp => rp.Role)
                .WithMany(r => r.RolePermissions)
                .HasForeignKey(rp => rp.RoleId);
            entity.HasOne(rp => rp.Permission)
                .WithMany(p => p.RolePermissions)
                .HasForeignKey(rp => rp.PermissionId);
        });

        modelBuilder.Entity<FeatureFlag>(entity =>
        {
            entity.HasIndex(f => f.Key).IsUnique();
        });

        modelBuilder.Entity<AppSetting>(entity =>
        {
            entity.HasIndex(s => s.Key).IsUnique();
        });
    }
}
