using System.Net;
using Blog.Core;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Blog.Tests;

/// <summary>The editor runs as an interactive server component, the only part of the blog that does.</summary>
public class EditorPageTests(BlogFactory factory) : IClassFixture<BlogFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_editor_loads_Blazor_with_one_WebSocket_to_the_hub_under_admin()
    {
        var html = await factory.CreateSignedInClient().GetStringAsync("/admin/posts/new", Ct);

        Assert.Contains("<script src=\"_framework/blazor.web.", html);
        // Replicas sit behind Cloudflare Tunnel: no negotiate round trip that could land on another pod (as in
        // n20-pad), and the hub path is under /admin so Access adds its token to the WebSocket request.
        Assert.Contains("withUrl(\"/admin/_blazor\", { skipNegotiation: true, transport: 1 })", html);
        Assert.Contains("id=\"title\"", html);
    }

    [Fact]
    public async Task The_editor_needs_an_owner_like_the_rest_of_admin()
    {
        var response = await factory.CreateClient().GetAsync("/admin/posts/new", Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public void The_hub_accepts_a_message_with_the_longest_post()
    {
        // Every keystroke sends the whole textarea; JSON can escape a character as 6 bytes.
        var hub = factory.Services.GetRequiredService<IOptions<HubOptions>>().Value;

        Assert.True(hub.MaximumReceiveMessageSize >= PostDraft.MaxBodyLength * 6L);
    }
}
