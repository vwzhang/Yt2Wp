using Microsoft.AspNetCore.Authorization;

namespace YtToWpApp.Web.Security;

public static class PermissionPolicies
{
    public const string ModuleYt2Wp = "Module.Yt2Wp";
    public const string ModuleIdentity = "Module.Identity";
    public const string ModuleAdmin = "Module.Admin";

    public static void AddPermissionPolicies(this AuthorizationOptions options)
    {
        options.AddPolicy(ModuleYt2Wp, policy => policy.RequireAssertion(context =>
            context.User.IsInRole("Admin") || context.User.HasClaim(AppPermissions.ClaimType, AppPermissions.ModuleYt2Wp)));

        options.AddPolicy(ModuleIdentity, policy => policy.RequireAssertion(context =>
            context.User.IsInRole("Admin") || context.User.HasClaim(AppPermissions.ClaimType, AppPermissions.ModuleIdentity)));

        options.AddPolicy(ModuleAdmin, policy => policy.RequireAssertion(context =>
            context.User.IsInRole("Admin") || context.User.HasClaim(AppPermissions.ClaimType, AppPermissions.ModuleAdmin)));
    }
}
