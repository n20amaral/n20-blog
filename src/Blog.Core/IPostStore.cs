namespace Blog.Core;

/// <summary>Where posts live. Every replica must see the same posts through it.</summary>
public interface IPostStore
{
    /// <summary>Published posts, newest first: the public list.</summary>
    Task<IReadOnlyList<Post>> ListPublishedAsync(CancellationToken ct = default);

    /// <summary>A published post by its address, or null (drafts are never public).</summary>
    Task<Post?> GetPublishedAsync(Slug slug, CancellationToken ct = default);

    /// <summary>Every post, drafts included, most recently edited first: the publishing area.</summary>
    Task<IReadOnlyList<Post>> ListAllAsync(CancellationToken ct = default);

    Task<Post?> GetAsync(Guid id, CancellationToken ct = default);

    /// <summary>Saves a new draft. Fails with <see cref="SaveStatus.SlugTaken"/> if another post has the slug.</summary>
    Task<SaveResult> CreateAsync(PostDraft draft, CancellationToken ct = default);

    /// <summary>Replaces title, slug, summary and body; publishing state stays as it is.</summary>
    Task<SaveResult> UpdateAsync(Guid id, PostDraft draft, CancellationToken ct = default);

    /// <summary>Makes the post public. Its date is the first publish; publishing again keeps it.</summary>
    Task<bool> PublishAsync(Guid id, CancellationToken ct = default);

    /// <summary>Turns the post back into a draft.</summary>
    Task<bool> UnpublishAsync(Guid id, CancellationToken ct = default);

    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);
}

/// <summary>What the author writes.</summary>
public sealed record PostDraft(string Title, Slug Slug, string Summary, string Body)
{
    /// <summary>About 15,000 words. The editor sends the whole text to the server as you type, so it has a limit.</summary>
    public const int MaxBodyLength = 100_000;
}

public sealed record Post(
    Guid Id,
    Slug Slug,
    string Title,
    string Summary,
    string Body,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? PublishedAt)
{
    public bool IsPublished => PublishedAt is not null;
}

public enum SaveStatus { Saved, SlugTaken, NotFound }

public sealed record SaveResult(SaveStatus Status, Post? Post = null);
