using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Blog.Core;
using Blog.Web.Auth;
using Blog.Web.Components;
using Blog.Web.Data;

var builder = WebApplication.CreateBuilder(args);

// Static server rendering for readers: plain HTML, no circuit or WebSocket, so any replica can serve any
// request. Only the publishing area under /admin is interactive.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddOwnerAccess();
// The editor sends the whole textarea on every keystroke. Allow the longest post even if every character is
// JSON-escaped (6 bytes), plus room for the envelope.
builder.Services.AddOptions<HubOptions>().Configure(hub =>
    hub.MaximumReceiveMessageSize = PostDraft.MaxBodyLength * 6L + 64 * 1024);
builder.Services.AddCascadingAuthenticationState();

var connectionString = builder.Configuration.GetConnectionString("Blog")
    ?? throw new InvalidOperationException("ConnectionStrings:Blog is required (env ConnectionStrings__Blog).");
builder.Services.AddDbContextFactory<BlogDbContext>(o => o.UseNpgsql(connectionString));
// Keys for antiforgery tokens and the publishing area's cookies, in Postgres so every replica (and every new
// pod after a restart) uses the same ones.
builder.Services.AddDataProtection()
    .SetApplicationName("n20-blog")
    .PersistKeysToDbContext<BlogDbContext>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IPostStore, EfPostStore>();

builder.Services.AddHealthChecks()
    .AddDbContextCheck<BlogDbContext>("database", tags: ["ready"]);

var app = builder.Build();

// `--migrate`: apply database migrations and exit. The Helm chart runs this once per release in a Job, so
// several replicas never migrate at the same time. Locally: dotnet run --project src/Blog.Web -- --migrate
if (args.Contains("--migrate"))
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<BlogDbContext>().Database.MigrateAsync();
    return;
}

// AddInteractiveServerRenderMode also maps the circuit hub at /_blazor, outside Cloudflare Access. The editor
// connects to /admin/_blazor instead, so the default hub (and its negotiate endpoint) answers a bare 404,
// before the status code pages, which would re-run a POST against /not-found.
// /_blazor/initializers and /_blazor/disconnect stay: the client calls them, and they open no circuit.
app.Use((context, next) =>
{
    var path = context.Request.Path;
    if (path.Equals("/_blazor", StringComparison.OrdinalIgnoreCase)
        || path.Equals("/_blazor/negotiate", StringComparison.OrdinalIgnoreCase))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return Task.CompletedTask;
    }
    return next(context);
});

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
// No HTTPS redirection or HSTS: TLS ends at Cloudflare, and cloudflared reaches the pod over plain HTTP.
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

// Liveness: the process is up. Runs no registered checks, so a broken dependency never restarts the pod.
app.MapHealthChecks("/healthz", new HealthCheckOptions { Predicate = _ => false });
// Readiness: checks tagged "ready" (the database).
app.MapHealthChecks("/readyz", new HealthCheckOptions { Predicate = c => c.Tags.Contains("ready") });

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();
// The publishing area's circuit. Cloudflare Access protects only /admin, so the WebSocket connects under it
// (App.razor points Blazor there), and the hub asks for the same owner policy as the pages.
app.MapBlazorHub("/admin/_blazor").RequireAuthorization(Policies.Owner);

app.Run();

public partial class Program;
