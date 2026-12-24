using GitHubInformer.Core;
using GitHubInformer.Data;
using GitHubInformer.Web;
using GitHubInformer.Web.Components;
using Microsoft.AspNetCore.Authentication.Negotiate;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);
builder.AddSharedSettings();
builder.AddHostLogging("web");

builder.Services.AddOptions<DashboardSettings>()
    .Bind(builder.Configuration.GetSection(DashboardSettings.SectionName))
    .Validate(s => s.AutoReloadIntervalMinutes is >= 0 and <= 1440, "Dashboard:AutoReloadIntervalMinutes must be between 0 (off) and 1440.")
    .ValidateOnStart();

var dashboardOpen = DashboardAccess.IsOpen(
    builder.Configuration[$"{DashboardSettings.SectionName}:{nameof(DashboardSettings.AuthorizedGroup)}"]);

builder.Services.AddAuthentication(NegotiateDefaults.AuthenticationScheme).AddNegotiate();
builder.Services.AddSingleton<IAuthorizationHandler, AuthorizedGroupHandler>();
builder.Services.AddAuthorization(o => o.FallbackPolicy = dashboardOpen
    ? null
    : new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .AddRequirements(new AuthorizedGroupRequirement())
        .Build());

builder.Services.AddSingleton<ISnapshotStore>(sp =>
    new SqliteSnapshotStore(sp.GetRequiredService<IOptions<SharedSettings>>().Value.DatabasePath));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHealthChecks()
    .AddCheck<HarvestFreshnessHealthCheck>("harvest-freshness", tags: [HarvestFreshnessHealthCheck.ReadyTag]);
builder.Services.AddRazorComponents();

var app = builder.Build();

if (dashboardOpen)
{
    DashboardAccess.LogOpen(app.Logger);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = c => c.Tags.Contains(HarvestFreshnessHealthCheck.ReadyTag) }).AllowAnonymous();
app.MapExports();
app.MapRazorComponents<App>();

await app.RunAsync().ConfigureAwait(false);
