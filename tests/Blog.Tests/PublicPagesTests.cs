using System.Net;
using Blog.Core;
using Microsoft.Extensions.DependencyInjection;

namespace Blog.Tests;

/// <summary>What readers see at blog.n20.space: the post list and each post, as plain server-rendered HTML.</summary>
public class PublicPagesTests : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly BlogFactory _factory = new();

    public ValueTask InitializeAsync() => _factory.InitializeAsync();

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    private IPostStore Store => _factory.Services.GetRequiredService<IPostStore>();

    private async Task<Post> PostAsync(string title, string summary, string body, bool publish = true)
    {
        var post = (await Store.CreateAsync(new PostDraft(title, Slug.FromTitle(title), summary, body), Ct)).Post!;
        if (publish)
        {
            await Store.PublishAsync(post.Id, Ct);
        }
        return (await Store.GetAsync(post.Id, Ct))!;
    }

    private Task<string> GetAsync(string path) => _factory.CreateClient().GetStringAsync(path, Ct);

    [Fact]
    public async Task The_home_page_lists_published_posts_newest_first_with_date_reading_time_and_summary()
    {
        await PostAsync("Older post", "From before.", "Text");
        var newer = await PostAsync("Moving to the mini-PC cluster", "Five small boxes.", string.Join(' ', Enumerable.Repeat("word", 450)));
        await PostAsync("Unfinished idea", "Not yet.", "Draft", publish: false);

        var html = await GetAsync("/");

        Assert.Contains("<a href=\"/posts/moving-to-the-mini-pc-cluster\">Moving to the mini-PC cluster</a>", html);
        Assert.Contains("<p class=\"summary\">Five small boxes.</p>", html);
        Assert.Contains($"<time datetime=\"{newer.PublishedAt:yyyy-MM-dd}\">{newer.PublishedAt:d MMM yyyy}</time> · 3 min read", html);
        Assert.True(html.IndexOf("Moving to the mini-PC cluster", StringComparison.Ordinal)
            < html.IndexOf("Older post", StringComparison.Ordinal));
        Assert.DoesNotContain("Unfinished idea", html);
    }

    [Fact]
    public async Task The_home_page_says_so_when_nothing_is_published()
    {
        await PostAsync("Draft only", "", "x", publish: false);

        Assert.Contains("No posts yet.", await GetAsync("/"));
    }

    [Fact]
    public async Task A_post_page_shows_the_title_date_and_the_rendered_Markdown()
    {
        var post = await PostAsync("Why I keep my homelab in Git", "Flux and SOPS.", "## The setup\n\nFlux *reconciles* it.");

        var html = await GetAsync("/posts/why-i-keep-my-homelab-in-git");

        Assert.Contains("<title>Why I keep my homelab in Git · n20.blog</title>", html);
        Assert.Contains("<meta name=\"description\" content=\"Flux and SOPS.\"", html);
        Assert.Contains("<h1>Why I keep my homelab in Git</h1>", html);
        Assert.Contains($"<time datetime=\"{post.PublishedAt:yyyy-MM-dd}\">{post.PublishedAt:d MMM yyyy}</time> · 1 min read", html);
        Assert.Contains("<div class=\"body\"><h2 id=\"the-setup\">The setup</h2>", html);
        Assert.Contains("<em>reconciles</em>", html);
    }

    [Fact]
    public async Task Post_text_is_never_rendered_as_raw_html()
    {
        await PostAsync("Careful <b>title</b>", "<i>sum</i>", "<script>alert(1)</script>");

        var html = await GetAsync("/posts/careful-b-title-b");

        Assert.Contains("Careful &lt;b&gt;title&lt;/b&gt;", html);
        Assert.DoesNotContain("<script>alert", html);
    }

    [Theory]
    [InlineData("/posts/unfinished-idea")]
    [InlineData("/posts/no-such-post")]
    [InlineData("/posts/Not-A-Slug")]
    public async Task Drafts_and_unknown_posts_are_404(string path)
    {
        await PostAsync("Unfinished idea", "", "Draft", publish: false);

        var response = await _factory.CreateClient().GetAsync(path, Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("Nothing here", await response.Content.ReadAsStringAsync(Ct));
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/posts/a-post")]
    public async Task Readers_download_no_script_and_nothing_from_other_hosts(string path)
    {
        await PostAsync("A post", "", "Text");

        var html = await GetAsync(path);

        Assert.DoesNotContain("<script", html);
        Assert.DoesNotContain("fonts.googleapis.com", html);
        Assert.Contains("<header class=\"masthead\">", html);
        Assert.Contains("<a class=\"brand\" href=\"/\">n20<span>.blog</span></a>", html);
    }
}
