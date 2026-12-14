using Microsoft.EntityFrameworkCore;
using Npgsql;
using Blog.Core;

namespace Blog.Web.Data;

/// <summary>
/// Posts in Postgres. A new DbContext per call: a Blazor Server circuit (the publishing area) lives for minutes
/// or hours, and a DbContext must not be shared that long or used by two calls at once.
/// </summary>
public sealed class EfPostStore(IDbContextFactory<BlogDbContext> contexts, TimeProvider time) : IPostStore
{
    public async Task<IReadOnlyList<Post>> ListPublishedAsync(CancellationToken ct = default)
    {
        await using var db = await contexts.CreateDbContextAsync(ct);
        var rows = await db.Posts.AsNoTracking()
            .Where(p => p.PublishedAt != null)
            .OrderByDescending(p => p.PublishedAt)
            .ToListAsync(ct);
        return rows.ConvertAll(ToPost);
    }

    public async Task<Post?> GetPublishedAsync(Slug slug, CancellationToken ct = default)
    {
        await using var db = await contexts.CreateDbContextAsync(ct);
        var row = await db.Posts.AsNoTracking()
            .SingleOrDefaultAsync(p => p.Slug == slug.Value && p.PublishedAt != null, ct);
        return row is null ? null : ToPost(row);
    }

    public async Task<IReadOnlyList<Post>> ListAllAsync(CancellationToken ct = default)
    {
        await using var db = await contexts.CreateDbContextAsync(ct);
        var rows = await db.Posts.AsNoTracking().OrderByDescending(p => p.UpdatedAt).ToListAsync(ct);
        return rows.ConvertAll(ToPost);
    }

    public async Task<Post?> GetAsync(Guid id, CancellationToken ct = default)
    {
        await using var db = await contexts.CreateDbContextAsync(ct);
        var row = await db.Posts.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, ct);
        return row is null ? null : ToPost(row);
    }

    public async Task<SaveResult> CreateAsync(PostDraft draft, CancellationToken ct = default)
    {
        await using var db = await contexts.CreateDbContextAsync(ct);
        var now = time.GetUtcNow();
        var row = new PostRow
        {
            Id = Guid.CreateVersion7(now),
            Slug = draft.Slug.Value,
            Title = draft.Title,
            Summary = draft.Summary,
            Body = draft.Body,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.Posts.Add(row);
        return await SaveAsync(db, row, ct);
    }

    public async Task<SaveResult> UpdateAsync(Guid id, PostDraft draft, CancellationToken ct = default)
    {
        await using var db = await contexts.CreateDbContextAsync(ct);
        var row = await db.Posts.SingleOrDefaultAsync(p => p.Id == id, ct);
        if (row is null)
        {
            return new SaveResult(SaveStatus.NotFound);
        }
        row.Slug = draft.Slug.Value;
        row.Title = draft.Title;
        row.Summary = draft.Summary;
        row.Body = draft.Body;
        row.UpdatedAt = time.GetUtcNow();
        return await SaveAsync(db, row, ct);
    }

    public async Task<bool> PublishAsync(Guid id, CancellationToken ct = default)
    {
        await using var db = await contexts.CreateDbContextAsync(ct);
        var now = time.GetUtcNow();
        // COALESCE in SQL: the first publish date wins, even if two tabs publish at once.
        var found = await db.Posts.Where(p => p.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.PublishedAt, p => p.PublishedAt ?? now), ct);
        return found == 1;
    }

    public async Task<bool> UnpublishAsync(Guid id, CancellationToken ct = default)
    {
        await using var db = await contexts.CreateDbContextAsync(ct);
        var found = await db.Posts.Where(p => p.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.PublishedAt, (DateTimeOffset?)null), ct);
        return found == 1;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var db = await contexts.CreateDbContextAsync(ct);
        return await db.Posts.Where(p => p.Id == id).ExecuteDeleteAsync(ct) == 1;
    }

    /// <summary>The unique index decides slug clashes, so two replicas saving at once can't both win.</summary>
    private static async Task<SaveResult> SaveAsync(BlogDbContext db, PostRow row, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return new SaveResult(SaveStatus.Saved, ToPost(row));
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return new SaveResult(SaveStatus.SlugTaken);
        }
    }

    private static Post ToPost(PostRow row) => new(
        row.Id,
        Slug.TryParse(row.Slug, out var slug) ? slug : Slug.FromTitle(row.Slug),
        row.Title,
        row.Summary,
        row.Body,
        row.CreatedAt,
        row.UpdatedAt,
        row.PublishedAt);
}
