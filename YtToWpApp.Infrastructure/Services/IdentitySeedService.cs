using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using YtToWpApp.Core.Entities;
using YtToWpApp.Infrastructure.Options;

namespace YtToWpApp.Infrastructure.Services;

public sealed class IdentitySeedService(
    UserManager<ApplicationUser> userManager,
    RoleManager<ApplicationRole> roleManager,
    AppDbContext dbContext,
    IOptions<AdminSeedOptions> options)
{
    private readonly AdminSeedOptions _options = options.Value;

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        await EnsureRoleAsync("Admin", "Full system administration.");
        await EnsureRoleAsync("Manager", "Manage channels, jobs, and operational settings.");
        await EnsureRoleAsync("User", "Use the dashboard.");
        await EnsureRoleAsync("Operator", "Operational access to jobs and content workflow.");
        await EnsureRoleAsync("Viewer", "Read-only dashboard access.");

        await EnsurePermissionAsync("admin.access", "Access admin area", cancellationToken);
        await EnsurePermissionAsync("module.yt2wp", "Access Yt2Wp module", cancellationToken);
        await EnsurePermissionAsync("module.identity", "Access identity module", cancellationToken);
        await EnsurePermissionAsync("module.admin", "Access admin module", cancellationToken);
        await EnsurePermissionAsync("channels.manage", "Manage channels", cancellationToken);
        await EnsurePermissionAsync("jobs.view", "View jobs", cancellationToken);
        await EnsurePermissionAsync("settings.manage", "Manage settings", cancellationToken);
        await EnsureFeatureAsync("youtube.polling", "YouTube polling", true, cancellationToken);
        await EnsureFeatureAsync("audio.extraction", "Audio extraction", true, cancellationToken);
        await EnsureFeatureAsync("wordpress.publishing", "WordPress publishing", true, cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);
        await EnsureAdminPermissionsAsync(cancellationToken);
        await EnsureRolePermissionAsync("Manager", "module.yt2wp", cancellationToken);
        await EnsureRolePermissionAsync("User", "module.yt2wp", cancellationToken);

        await EnsureUserAsync(_options.Email, _options.DisplayName, _options.Password, "Admin");
        await EnsureUserAsync("manager@local", "Manager", "Happy1..", "Manager");
        await EnsureUserAsync("user@local", "User", "Happy1..", "User");
    }

    private async Task EnsureRoleAsync(string name, string description)
    {
        var role = await roleManager.FindByNameAsync(name);
        if (role is null)
        {
            role = new ApplicationRole
            {
                Id = Guid.NewGuid(),
                Name = name,
                Description = description,
                CreatedAt = DateTimeOffset.UtcNow
            };
            var result = await roleManager.CreateAsync(role);
            if (!result.Succeeded)
            {
                throw new InvalidOperationException($"Could not seed role {name}: " + string.Join("; ", result.Errors.Select(e => e.Description)));
            }
        }
    }

    private async Task EnsurePermissionAsync(string key, string name, CancellationToken cancellationToken)
    {
        if (dbContext.Permissions.Any(p => p.Key == key))
        {
            return;
        }

        dbContext.Permissions.Add(new Permission
        {
            Id = Guid.NewGuid(),
            Key = key,
            Name = name,
            CreatedAt = DateTimeOffset.UtcNow
        });
        await Task.CompletedTask;
    }

    private async Task EnsureFeatureAsync(string key, string name, bool enabled, CancellationToken cancellationToken)
    {
        if (dbContext.FeatureFlags.Any(f => f.Key == key))
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;
        dbContext.FeatureFlags.Add(new FeatureFlag
        {
            Id = Guid.NewGuid(),
            Key = key,
            Name = name,
            Enabled = enabled,
            CreatedAt = now,
            UpdatedAt = now
        });
        await Task.CompletedTask;
    }

    private async Task EnsureAdminPermissionsAsync(CancellationToken cancellationToken)
    {
        var adminRole = await roleManager.FindByNameAsync("Admin");
        if (adminRole is null)
        {
            return;
        }

        var permissions = dbContext.Permissions.ToList();
        foreach (var permission in permissions)
        {
            if (!dbContext.RolePermissions.Any(rp => rp.RoleId == adminRole.Id && rp.PermissionId == permission.Id))
            {
                dbContext.RolePermissions.Add(new RolePermission
                {
                    RoleId = adminRole.Id,
                    PermissionId = permission.Id,
                    CreatedAt = DateTimeOffset.UtcNow
                });
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task EnsureRolePermissionAsync(string roleName, string permissionKey, CancellationToken cancellationToken)
    {
        var role = await roleManager.FindByNameAsync(roleName);
        var permission = await dbContext.Permissions.FirstOrDefaultAsync(p => p.Key == permissionKey, cancellationToken);
        if (role is null || permission is null)
        {
            return;
        }

        if (await dbContext.RolePermissions.AnyAsync(rp => rp.RoleId == role.Id && rp.PermissionId == permission.Id, cancellationToken))
        {
            return;
        }

        dbContext.RolePermissions.Add(new RolePermission
        {
            RoleId = role.Id,
            PermissionId = permission.Id,
            CreatedAt = DateTimeOffset.UtcNow
        });
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task EnsureUserAsync(string email, string displayName, string password, string roleName)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser
            {
                Id = Guid.NewGuid(),
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                DisplayName = displayName,
                Enabled = true,
                CreatedAt = DateTimeOffset.UtcNow
            };

            var createResult = await userManager.CreateAsync(user, password);
            if (!createResult.Succeeded)
            {
                throw new InvalidOperationException($"Could not seed user {email}: " + string.Join("; ", createResult.Errors.Select(e => e.Description)));
            }
        }
        else
        {
            user.DisplayName = displayName;
            user.Enabled = true;
            await userManager.UpdateAsync(user);

            if (!await userManager.CheckPasswordAsync(user, password))
            {
                if (await userManager.HasPasswordAsync(user))
                {
                    var removeResult = await userManager.RemovePasswordAsync(user);
                    if (!removeResult.Succeeded)
                    {
                        throw new InvalidOperationException($"Could not reset password for {email}: " + string.Join("; ", removeResult.Errors.Select(e => e.Description)));
                    }
                }

                var addResult = await userManager.AddPasswordAsync(user, password);
                if (!addResult.Succeeded)
                {
                    throw new InvalidOperationException($"Could not set password for {email}: " + string.Join("; ", addResult.Errors.Select(e => e.Description)));
                }
            }
        }

        if (!await userManager.IsInRoleAsync(user, roleName))
        {
            await userManager.AddToRoleAsync(user, roleName);
        }
    }
}
