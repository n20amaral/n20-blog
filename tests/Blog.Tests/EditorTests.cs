using Blog.Core;
using Blog.Web.Components.Pages.Admin;
using Blog.Web.Data;
using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Blog.Tests;

/// <summary>Writing, previewing, saving, publishing and deleting a post in /admin/posts/... (real Postgres store).</summary>
public class EditorTests : BunitContext, IAsyncLifetime
{
    private static CancellationToken Ct => Xunit.TestContext.Current.CancellationToken;

    private readonly PostgresDatabase _database = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 14, 14, 2, 0, TimeSpan.Zero));
    private IPostStore _store = null!;

    public async ValueTask InitializeAsync()
    {
        await _database.InitializeAsync();
        _store = new EfPostStore(_database.Contexts, _time);
        Services.AddSingleton(_store);
        Services.AddSingleton<TimeProvider>(_time);
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));
    }

    public new async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _database.DisposeAsync();
    }

    private IRenderedComponent<EditPost> OpenNew() => Render<EditPost>();

    /// <summary>Opens an existing post and waits until it has loaded from the database.</summary>
    private IRenderedComponent<EditPost> Open(Guid id)
    {
        var page = Render<EditPost>(p => p.Add(x => x.Id, id));
        page.WaitForAssertion(() => Assert.True(page.FindAll("#title, .missing").Count > 0), TimeSpan.FromSeconds(5));
        return page;
    }

    private async Task<Post> ExistingAsync(string title = "Hello world", string body = "Body", bool publish = false)
    {
        var post = (await _store.CreateAsync(new PostDraft(title, Slug.FromTitle(title), "Sum", body), Ct)).Post!;
        if (publish)
        {
            await _store.PublishAsync(post.Id, Ct);
        }
        return post;
    }

    private static string Value(IRenderedComponent<EditPost> page, string selector) =>
        page.Find(selector).GetAttribute("value") ?? page.Find(selector).TextContent;

    private static string Status(IRenderedComponent<EditPost> page) => page.Find("[role=status]").TextContent;

    private string CurrentUri => Services.GetRequiredService<BunitNavigationManager>().Uri;

    [Fact]
    public void Typing_a_title_fills_in_the_address()
    {
        var page = OpenNew();

        page.Find("#title").Input("Olá, Lisboa!");

        Assert.Equal("ola-lisboa", Value(page, "#slug"));
    }

    [Fact]
    public void An_address_typed_by_hand_is_kept_when_the_title_changes()
    {
        var page = OpenNew();

        page.Find("#slug").Input("my-own");
        page.Find("#title").Input("Something else");

        Assert.Equal("my-own", Value(page, "#slug"));
    }

    [Fact]
    public void The_preview_shows_the_rendered_Markdown_as_you_type()
    {
        var page = OpenNew();

        page.Find("#body").Input("## Hello\n\nSome *text*");

        var preview = page.Find(".preview .body").InnerHtml;
        Assert.Contains("<h2 id=\"hello\">Hello</h2>", preview);
        Assert.Contains("<em>text</em>", preview);
    }

    [Fact]
    public async Task Saving_a_new_post_stores_a_draft_and_opens_its_own_address()
    {
        var page = OpenNew();
        page.Find("#title").Input("First post");
        page.Find("#summary").Input("A start.");
        page.Find("#body").Input("Hello");

        await page.Find("button.save").ClickAsync(new());

        var stored = Assert.Single(await _store.ListAllAsync(Ct));
        Assert.Equal(("First post", "first-post", "A start.", "Hello", false),
            (stored.Title, stored.Slug.Value, stored.Summary, stored.Body, stored.IsPublished));
        Assert.EndsWith($"/admin/posts/{stored.Id}", CurrentUri);
    }

    [Fact]
    public async Task A_post_needs_a_title()
    {
        var page = OpenNew();
        page.Find("#body").Input("Text");

        await page.Find("button.save").ClickAsync(new());

        Assert.Contains("Give the post a title.", page.Markup);
        Assert.Empty(await _store.ListAllAsync(Ct));
    }

    [Fact]
    public async Task A_malformed_address_is_explained_and_not_saved()
    {
        var page = OpenNew();
        page.Find("#title").Input("Title");
        page.Find("#slug").Input("Not Valid");

        await page.Find("button.save").ClickAsync(new());

        Assert.Contains("Use lowercase letters, digits and single hyphens.", page.Markup);
        Assert.Empty(await _store.ListAllAsync(Ct));
    }

    [Fact]
    public async Task An_address_another_post_uses_is_refused()
    {
        await ExistingAsync("Taken");
        var page = OpenNew();
        page.Find("#title").Input("Taken");

        await page.Find("button.save").ClickAsync(new());

        Assert.Contains("Another post already uses this address.", page.Markup);
        Assert.Single(await _store.ListAllAsync(Ct));
    }

    [Fact]
    public async Task A_body_over_the_limit_is_refused()
    {
        var page = OpenNew();
        page.Find("#title").Input("Long");
        page.Find("#body").Input(new string('a', PostDraft.MaxBodyLength + 1));

        await page.Find("button.save").ClickAsync(new());

        Assert.Contains("The post is too long", page.Markup);
        Assert.Empty(await _store.ListAllAsync(Ct));
    }

    [Fact]
    public async Task An_existing_post_opens_with_its_text_and_saves_changes()
    {
        var post = await ExistingAsync("Hello world", "Old body");
        var page = Open(post.Id);
        Assert.Equal("Hello world", Value(page, "#title"));
        Assert.Equal("hello-world", Value(page, "#slug"));
        Assert.Equal("Sum", Value(page, "#summary"));
        Assert.Equal("Old body", Value(page, "#body"));

        _time.Advance(TimeSpan.FromMinutes(3));
        page.Find("#title").Input("Hello again");
        page.Find("#body").Input("New body");
        Assert.Contains("Unsaved changes", Status(page));
        await page.Find("button.save").ClickAsync(new());

        var stored = await _store.GetAsync(post.Id, Ct);
        Assert.Equal(("Hello again", "hello-world", "New body"), (stored!.Title, stored.Slug.Value, stored.Body));
        Assert.Contains("Saved 14:05", Status(page));
    }

    [Fact]
    public async Task Publishing_saves_first_then_makes_the_post_public()
    {
        var post = await ExistingAsync();
        var page = Open(post.Id);
        page.Find("#body").Input("Final text");

        await page.Find("button.publish").ClickAsync(new());

        var stored = await _store.GetAsync(post.Id, Ct);
        Assert.True(stored!.IsPublished);
        Assert.Equal("Final text", stored.Body);
        Assert.Contains("Published 14 Dec 2026", Status(page));
        Assert.Equal("/posts/hello-world", page.Find("a.view").GetAttribute("href"));
        Assert.Empty(page.FindAll("button.publish"));
    }

    [Fact]
    public async Task Unpublishing_turns_it_back_into_a_draft()
    {
        var post = await ExistingAsync(publish: true);
        var page = Open(post.Id);

        await page.Find("button.unpublish").ClickAsync(new());

        Assert.False((await _store.GetAsync(post.Id, Ct))!.IsPublished);
        Assert.Empty(page.FindAll("a.view"));
        Assert.NotEmpty(page.FindAll("button.publish"));
    }

    [Fact]
    public async Task Deleting_asks_once_more_then_deletes_and_returns_to_the_list()
    {
        var post = await ExistingAsync();
        var page = Open(post.Id);

        await page.Find("button.delete").ClickAsync(new());
        Assert.NotNull(await _store.GetAsync(post.Id, Ct));

        await page.Find("button.confirm-delete").ClickAsync(new());

        Assert.Null(await _store.GetAsync(post.Id, Ct));
        Assert.EndsWith("/admin", CurrentUri);
    }

    [Fact]
    public void A_new_post_cannot_be_published_or_deleted_before_it_is_saved()
    {
        var page = OpenNew();

        Assert.Empty(page.FindAll("button.publish"));
        Assert.Empty(page.FindAll("button.delete"));
    }

    [Fact]
    public void An_unknown_post_says_so()
    {
        var page = Open(Guid.NewGuid());

        Assert.Contains("This post doesn't exist.", page.Markup);
        Assert.Empty(page.FindAll("textarea"));
    }
}
