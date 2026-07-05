using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MudBlazor.Services;
using YtToWpApp.Core.Entities;
using YtToWpApp.Infrastructure;
using YtToWpApp.Infrastructure.Jobs;
using YtToWpApp.Infrastructure.Options;
using YtToWpApp.Infrastructure.Services;
using YtToWpApp.Web.Components;
using YtToWpApp.Web.Security;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddMudServices();

var connectionString = builder.Configuration.GetConnectionString("Default");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException("Connection string 'Default' was not found.");
}

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString, npgsql =>
    {
        npgsql.SetPostgresVersion(18, 0);
        npgsql.EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(30), errorCodesToAdd: null);
    }));

builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme)
    .AddIdentityCookies();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/login";
    options.AccessDeniedPath = "/access-denied";
});
builder.Services.AddAuthorization(options => options.AddPermissionPolicies());
builder.Services.AddIdentityCore<ApplicationUser>(options =>
    {
        options.SignIn.RequireConfirmedAccount = false;
        options.Password.RequiredLength = 8;
        options.Password.RequireNonAlphanumeric = false;
        options.Password.RequireUppercase = false;
    })
    .AddRoles<ApplicationRole>()
    .AddEntityFrameworkStores<AppDbContext>()
    .AddSignInManager()
    .AddDefaultTokenProviders();

builder.Services.AddScoped<IChannelService, ChannelService>();
builder.Services.AddScoped<IAppSettingsService, AppSettingsService>();
builder.Services.Configure<YtDlpOptions>(builder.Configuration.GetSection("YtDlp"));
builder.Services.Configure<WordPressOptions>(builder.Configuration.GetSection("WordPress"));
builder.Services.Configure<AdminSeedOptions>(builder.Configuration.GetSection("AdminSeed"));
builder.Services.AddScoped<IdentitySeedService>();
builder.Services.AddHttpClient<YtDlpBinaryInstallerService>();
builder.Services.AddScoped<IClaimsTransformation, PermissionClaimsTransformation>();
builder.Services.AddSingleton<IYtDlpService, YtDlpService>();
builder.Services.AddHttpClient<IYouTubeChannelMetadataService, YouTubeChannelMetadataService>();
builder.Services.AddHttpClient<IWordPressClient, WordPressClient>();
builder.Services.AddHostedService<ChannelPollJob>();
builder.Services.AddHostedService<AudioExtractionJob>();
builder.Services.AddHostedService<WordPressPublishJob>();

var app = builder.Build();
using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await dbContext.Database.MigrateAsync();
    await dbContext.Database.ExecuteSqlRawAsync("""ALTER TABLE "Videos" ADD COLUMN IF NOT EXISTS "Description" text;""");
    await dbContext.Database.ExecuteSqlRawAsync("""ALTER TABLE "Channels" ADD COLUMN IF NOT EXISTS "ExcludedTitleKeywords" text;""");
    await dbContext.Database.ExecuteSqlRawAsync("""
        CREATE TABLE IF NOT EXISTS "AppSettings" (
            "Id" uuid NOT NULL,
            "Key" text NOT NULL,
            "Value" text NOT NULL,
            "IsSecret" boolean NOT NULL,
            "CreatedAt" timestamp with time zone NOT NULL,
            "UpdatedAt" timestamp with time zone NOT NULL,
            CONSTRAINT "PK_AppSettings" PRIMARY KEY ("Id")
        );
        """);
    await dbContext.Database.ExecuteSqlRawAsync("""
        CREATE UNIQUE INDEX IF NOT EXISTS "IX_AppSettings_Key" ON "AppSettings" ("Key");
        """);
    await scope.ServiceProvider.GetRequiredService<YtDlpBinaryInstallerService>().EnsureInstalledAsync();
    await scope.ServiceProvider.GetRequiredService<IdentitySeedService>().SeedAsync();
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapPost("/account/login", async (
    HttpContext httpContext,
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager,
    [FromForm] LoginRequest request) =>
{
    var user = await userManager.FindByEmailAsync(request.Email);
    if (user is null || !user.Enabled)
    {
        return Results.Redirect("/login?error=1");
    }

    var result = await signInManager.PasswordSignInAsync(user, request.Password, request.RememberMe == true, lockoutOnFailure: true);
    if (!result.Succeeded)
    {
        return Results.Redirect("/login?error=1");
    }

    user.LastLoginAt = DateTimeOffset.UtcNow;
    await userManager.UpdateAsync(user);
    var returnUrl = NormalizeLocalReturnUrl(request.ReturnUrl);
    return Results.Redirect(returnUrl);
}).DisableAntiforgery();

app.MapPost("/account/change-password", async (
    HttpContext httpContext,
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    [FromForm] ChangePasswordRequest request) =>
{
    if (string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword != request.ConfirmPassword)
    {
        return Results.Redirect("/change-password?status=mismatch");
    }

    var user = await userManager.GetUserAsync(httpContext.User);
    if (user is null)
    {
        return Results.Redirect("/login?returnUrl=/change-password");
    }

    var result = await userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
    if (!result.Succeeded)
    {
        return Results.Redirect("/change-password?status=failed");
    }

    await signInManager.RefreshSignInAsync(user);
    return Results.Redirect("/change-password?status=changed");
}).DisableAntiforgery().RequireAuthorization();

app.MapPost("/account/forgot-password", async (
    UserManager<ApplicationUser> userManager,
    [FromForm] ForgotPasswordRequest request) =>
{
    if (!string.IsNullOrWhiteSpace(request.Email))
    {
        var user = await userManager.FindByEmailAsync(request.Email);
        if (user is not null && user.Enabled)
        {
            _ = await userManager.GeneratePasswordResetTokenAsync(user);
        }
    }

    return Results.Redirect("/forgot-password?submitted=1");
}).DisableAntiforgery();

app.MapPost("/account/forgot-user-id", async (
    IWebHostEnvironment environment,
    UserManager<ApplicationUser> userManager,
    [FromForm] ForgotUserIdRequest request) =>
{
    var redirectUrl = "/forgot-user-id?submitted=1";
    if (environment.IsDevelopment() && !string.IsNullOrWhiteSpace(request.DisplayName))
    {
        var normalizedDisplayName = request.DisplayName.Trim();
        var user = await userManager.Users
            .Where(u => u.Enabled && u.DisplayName == normalizedDisplayName)
            .OrderBy(u => u.Email)
            .FirstOrDefaultAsync();
        if (!string.IsNullOrWhiteSpace(user?.Email))
        {
            redirectUrl += $"&userId={Uri.EscapeDataString(user.Email)}";
        }
    }

    return Results.Redirect(redirectUrl);
}).DisableAntiforgery();

app.MapPost("/account/logout", async (SignInManager<ApplicationUser> signInManager) =>
{
    await signInManager.SignOutAsync();
    return Results.Redirect("/login");
}).DisableAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();

static string NormalizeLocalReturnUrl(string? returnUrl)
{
    if (string.IsNullOrWhiteSpace(returnUrl) || !returnUrl.StartsWith('/') || returnUrl.StartsWith("//"))
    {
        return "/";
    }

    return returnUrl;
}

public sealed class LoginRequest
{
    public string Email { get; init; } = string.Empty;
    public string Password { get; init; } = string.Empty;
    public bool RememberMe { get; init; }
    public string? ReturnUrl { get; init; }
}
public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword, string ConfirmPassword);
public sealed record ForgotPasswordRequest(string Email);
public sealed record ForgotUserIdRequest(string DisplayName);
