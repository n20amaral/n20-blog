using Blog.Core;
using Microsoft.Extensions.DependencyInjection;

namespace Blog.Tests;

/// <summary>/admin: every post, drafts included, with a way to start a new one and to log out.</summary>
public class AdminListTests : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly BlogFactory _factory = new();

    public ValueTask InitializeAsync() => _factory.InitializeAsync();

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    private IPostStore Store => _factory.Services.GetRequiredService<IPostStore>();

    private async Task<Post> PostAsync(string title, bool publish)
    {
        var post = (await Store.CreateAsync(new PostDraft(title, Slug.FromTitle(title), "", "Body"), Ct)).Post!;
        if (publish)
        {
            await Store.PublishAsync(post.Id, Ct);
        }
        return (await Store.GetAsync(post.Id, Ct))!;
    }

    private Task<string> AdminAsync() => _factory.CreateSignedInClient().GetStringAsync("/admin", Ct);

    [Fact]
    public async Task Lists_drafts_and_published_posts_with_their_state_and_an_edit_link()
    {
        var draft = await PostAsync("A draft about backups", publish: false);
        var published = await PostAsync("Moving to the mini-PC cluster", publish: true);

        var html = await AdminAsync();

        Assert.Contains($"<a href=\"/admin/posts/{draft.Id}\">A draft about backups</a>", html);
        Assert.Contains("<span class=\"badge\">Draft</span>", html);
        Assert.Contains($"<a href=\"/admin/posts/{published.Id}\">Moving to the mini-PC cluster</a>", html);
        Assert.Contains("<span class=\"badge pub\">Published</span>", html);
        Assert.Contains($"Published {published.PublishedAt:d MMM yyyy}", html);
    }

    [Fact]
    public async Task Says_so_when_there_are_no_posts_and_offers_a_new_one()
    {
        var html = await AdminAsync();

        Assert.Contains("No posts yet.", html);
        Assert.Contains("<a class=\"btn primary\" href=\"/admin/posts/new\">New post</a>", html);
    }

    [Fact]
    public async Task Shows_who_is_signed_in_the_version_and_a_logout_that_ends_the_Access_session()
    {
        var html = await AdminAsync();

        Assert.Contains(TestTokens.OwnerEmail, html);
        Assert.Contains("<span class=\"version\" title=\"Running version\">", html);
        // Team-domain logout: the Access cookie is scoped to /admin, so an app-domain logout can't clear it.
        Assert.Contains(
            $"href=\"{TestTokens.TeamDomain}/cdn-cgi/access/logout?returnTo=http%3A%2F%2Flocalhost%2F\"",
            html);
    }

    [Fact]
    public async Task Search_engines_are_asked_not_to_index_it()
    {
        Assert.Contains("<meta name=\"robots\" content=\"noindex\"", await AdminAsync());
    }
}
