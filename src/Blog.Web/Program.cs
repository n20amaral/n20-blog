using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Blog.Web.Components;

var builder = WebApplication.CreateBuilder(args);

// Static server rendering: readers get plain HTML, no circuit or WebSocket, so any replica can serve any
// request. The publishing area (milestone 4) adds interactivity only where it is needed.
builder.Services.AddRazorComponents();

builder.Services.AddHealthChecks();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
// No HTTPS redirection or HSTS: TLS ends at Cloudflare, and cloudflared reaches the pod over plain HTTP.
app.UseAntiforgery();

// Liveness: the process is up. Runs no registered checks, so a broken dependency never restarts the pod.
app.MapHealthChecks("/healthz", new HealthCheckOptions { Predicate = _ => false });
// Readiness: checks tagged "ready" (the database, from milestone 2).
app.MapHealthChecks("/readyz", new HealthCheckOptions { Predicate = c => c.Tags.Contains("ready") });

app.MapStaticAssets();
app.MapRazorComponents<App>();

app.Run();

public partial class Program;
