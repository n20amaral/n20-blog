using Blog.Core;
using Blog.Web.Data;
using Microsoft.Extensions.Time.Testing;

namespace Blog.Tests;

/// <summary>Posts in Postgres, so every replica serves the same posts.</summary>
public class PostStoreTests : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly PostgresDatabase _database = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 14, 15, 0, 0, TimeSpan.Zero));
    private EfPostStore _store = null!;

    public async ValueTask InitializeAsync()
    {
        await _database.InitializeAsync();
        _store = new EfPostStore(_database.Contexts, _time);
    }

    public ValueTask DisposeAsync() => _database.DisposeAsync();

    private static PostDraft Draft(string title, string body = "Body", string summary = "Summary") =>
        new(title, Slug.FromTitle(title), summary, body);

    private async Task<Post> CreateAsync(string title, string body = "Body")
    {
        var result = await _store.CreateAsync(Draft(title, body), Ct);
        Assert.Equal(SaveStatus.Saved, result.Status);
        return result.Post!;
    }

    [Fact]
    public async Task A_new_post_is_a_draft_with_what_was_written()
    {
        var post = await CreateAsync("Hello world", "Some *Markdown*");

        var stored = await _store.GetAsync(post.Id, Ct);

        Assert.NotNull(stored);
        Assert.Equal("Hello world", stored.Title);
        Assert.Equal("hello-world", stored.Slug.Value);
        Assert.Equal("Summary", stored.Summary);
        Assert.Equal("Some *Markdown*", stored.Body);
        Assert.Equal(_time.GetUtcNow(), stored.CreatedAt);
        Assert.Equal(_time.GetUtcNow(), stored.UpdatedAt);
        Assert.False(stored.IsPublished);
    }

    [Fact]
    public async Task Drafts_are_not_public()
    {
        var post = await CreateAsync("Secret draft");

        Assert.Empty(await _store.ListPublishedAsync(Ct));
        Assert.Null(await _store.GetPublishedAsync(post.Slug, Ct));
    }

    [Fact]
    public async Task Published_posts_are_public_newest_first()
    {
        var older = await CreateAsync("Older");
        var newer = await CreateAsync("Newer");
        await CreateAsync("Still a draft");

        await _store.PublishAsync(older.Id, Ct);
        _time.Advance(TimeSpan.FromDays(1));
        await _store.PublishAsync(newer.Id, Ct);

        var list = await _store.ListPublishedAsync(Ct);

        Assert.Equal(["Newer", "Older"], list.Select(p => p.Title));
        Assert.Equal(_time.GetUtcNow(), list[0].PublishedAt);
        Assert.Equal("Older", (await _store.GetPublishedAsync(older.Slug, Ct))?.Title);
    }

    [Fact]
    public async Task Publishing_again_keeps_the_first_publish_date()
    {
        var post = await CreateAsync("Once");
        await _store.PublishAsync(post.Id, Ct);
        var first = _time.GetUtcNow();

        _time.Advance(TimeSpan.FromHours(3));
        await _store.PublishAsync(post.Id, Ct);

        Assert.Equal(first, (await _store.GetAsync(post.Id, Ct))?.PublishedAt);
    }

    [Fact]
    public async Task Unpublishing_makes_it_a_draft_again()
    {
        var post = await CreateAsync("Oops");
        await _store.PublishAsync(post.Id, Ct);

        Assert.True(await _store.UnpublishAsync(post.Id, Ct));

        Assert.Empty(await _store.ListPublishedAsync(Ct));
        Assert.False((await _store.GetAsync(post.Id, Ct))!.IsPublished);
    }

    [Fact]
    public async Task Editing_changes_the_text_and_the_edit_time_but_not_the_publish_state()
    {
        var post = await CreateAsync("First title");
        await _store.PublishAsync(post.Id, Ct);
        var published = _time.GetUtcNow();
        _time.Advance(TimeSpan.FromMinutes(5));

        var result = await _store.UpdateAsync(post.Id, Draft("Better title", "New body", "New summary"), Ct);

        Assert.Equal(SaveStatus.Saved, result.Status);
        var stored = await _store.GetAsync(post.Id, Ct);
        Assert.Equal("Better title", stored!.Title);
        Assert.Equal("better-title", stored.Slug.Value);
        Assert.Equal("New body", stored.Body);
        Assert.Equal("New summary", stored.Summary);
        Assert.Equal(_time.GetUtcNow(), stored.UpdatedAt);
        Assert.Equal(published, stored.PublishedAt);
    }

    [Fact]
    public async Task Two_posts_cannot_share_a_slug()
    {
        var first = await CreateAsync("Same title");
        var second = await CreateAsync("Other title");

        Assert.Equal(SaveStatus.SlugTaken, (await _store.CreateAsync(Draft("Same title"), Ct)).Status);
        Assert.Equal(SaveStatus.SlugTaken, (await _store.UpdateAsync(second.Id, Draft("Same title"), Ct)).Status);
        Assert.Equal("other-title", (await _store.GetAsync(second.Id, Ct))!.Slug.Value);
        // Saving a post with its own slug is fine.
        Assert.Equal(SaveStatus.Saved, (await _store.UpdateAsync(first.Id, Draft("Same title", "edit"), Ct)).Status);
    }

    [Fact]
    public async Task The_publishing_list_has_every_post_most_recently_edited_first()
    {
        var a = await CreateAsync("A");
        _time.Advance(TimeSpan.FromMinutes(1));
        await CreateAsync("B");
        _time.Advance(TimeSpan.FromMinutes(1));
        await _store.UpdateAsync(a.Id, Draft("A", "edited"), Ct);
        await _store.PublishAsync(a.Id, Ct);

        Assert.Equal(["A", "B"], (await _store.ListAllAsync(Ct)).Select(p => p.Title));
    }

    [Fact]
    public async Task Deleting_removes_the_post()
    {
        var post = await CreateAsync("Gone");

        Assert.True(await _store.DeleteAsync(post.Id, Ct));

        Assert.Null(await _store.GetAsync(post.Id, Ct));
        Assert.Empty(await _store.ListAllAsync(Ct));
    }

    [Fact]
    public async Task Unknown_ids_are_reported_not_thrown()
    {
        var id = Guid.NewGuid();

        Assert.Null(await _store.GetAsync(id, Ct));
        Assert.Equal(SaveStatus.NotFound, (await _store.UpdateAsync(id, Draft("X"), Ct)).Status);
        Assert.False(await _store.PublishAsync(id, Ct));
        Assert.False(await _store.UnpublishAsync(id, Ct));
        Assert.False(await _store.DeleteAsync(id, Ct));
    }

    [Fact]
    public async Task Another_replica_sees_the_same_posts()
    {
        var post = await CreateAsync("Shared");
        await _store.PublishAsync(post.Id, Ct);

        var otherReplica = new EfPostStore(_database.Contexts, TimeProvider.System);

        Assert.Equal("Shared", (await otherReplica.GetPublishedAsync(post.Slug, Ct))?.Title);
    }
}
