using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using YtToWpApp.Infrastructure;

namespace YtToWpApp.Web.Security;

public sealed class PermissionClaimsTransformation(AppDbContext dbContext) : IClaimsTransformation
{
    private const string PermissionsLoadedClaim = "permissions.loaded";

    public async Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        if (principal.Identity?.IsAuthenticated != true ||
            principal.HasClaim(PermissionsLoadedClaim, "true") ||
            principal.Identity is not ClaimsIdentity identity)
        {
            return principal;
        }

        var roleNames = principal.FindAll(identity.RoleClaimType)
            .Select(c => c.Value)
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (roleNames.Count == 0)
        {
            identity.AddClaim(new Claim(PermissionsLoadedClaim, "true"));
            return principal;
        }

        var permissions = await dbContext.RolePermissions
            .AsNoTracking()
            .Where(rolePermission => roleNames.Contains(rolePermission.Role.Name!))
            .Select(rolePermission => rolePermission.Permission.Key)
            .Distinct()
            .ToListAsync();

        foreach (var permission in permissions)
        {
            identity.AddClaim(new Claim(AppPermissions.ClaimType, permission));
        }

        identity.AddClaim(new Claim(PermissionsLoadedClaim, "true"));
        return principal;
    }
}
