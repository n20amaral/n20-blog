using Microsoft.EntityFrameworkCore;
using Blog.Core;

namespace Blog.Web.Data;

public sealed class EfPostStore(IDbContextFactory<BlogDbContext> contexts, TimeProvider time) : IPostStore
{
    public Task<IReadOnlyList<Post>> ListPublishedAsync(CancellationToken ct = default) => throw new NotImplementedException();
    public Task<Post?> GetPublishedAsync(Slug slug, CancellationToken ct = default) => throw new NotImplementedException();
    public Task<IReadOnlyList<Post>> ListAllAsync(CancellationToken ct = default) => throw new NotImplementedException();
    public Task<Post?> GetAsync(Guid id, CancellationToken ct = default) => throw new NotImplementedException();
    public Task<SaveResult> CreateAsync(PostDraft draft, CancellationToken ct = default) => throw new NotImplementedException();
    public Task<SaveResult> UpdateAsync(Guid id, PostDraft draft, CancellationToken ct = default) => throw new NotImplementedException();
    public Task<bool> PublishAsync(Guid id, CancellationToken ct = default) => throw new NotImplementedException();
    public Task<bool> UnpublishAsync(Guid id, CancellationToken ct = default) => throw new NotImplementedException();
    public Task<bool> DeleteAsync(Guid id, CancellationToken ct = default) => throw new NotImplementedException();

    private IDbContextFactory<BlogDbContext> Contexts => contexts;
    private TimeProvider Time => time;
}
