using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Blog.Core;

namespace Blog.Web.Data;

public sealed class BlogDbContext(DbContextOptions<BlogDbContext> options)
    : DbContext(options), IDataProtectionKeyContext
{
    public DbSet<PostRow> Posts => Set<PostRow>();

    /// <summary>ASP.NET Data Protection keys (antiforgery tokens, auth cookies), shared by all replicas.</summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<PostRow>(post =>
        {
            post.ToTable("posts");
            post.HasKey(p => p.Id);
            post.Property(p => p.Id).HasColumnName("id");
            post.Property(p => p.Slug).HasColumnName("slug").HasMaxLength(Slug.MaxLength);
            post.Property(p => p.Title).HasColumnName("title");
            post.Property(p => p.Summary).HasColumnName("summary");
            post.Property(p => p.Body).HasColumnName("body");
            post.Property(p => p.CreatedAt).HasColumnName("created_at");
            post.Property(p => p.UpdatedAt).HasColumnName("updated_at");
            post.Property(p => p.PublishedAt).HasColumnName("published_at");
            post.HasIndex(p => p.Slug).IsUnique();
            post.HasIndex(p => p.PublishedAt); // the public list
        });

        model.Entity<DataProtectionKey>(key =>
        {
            key.ToTable("data_protection_keys");
            key.Property(k => k.Id).HasColumnName("id");
            key.Property(k => k.FriendlyName).HasColumnName("friendly_name");
            key.Property(k => k.Xml).HasColumnName("xml");
        });
    }
}

public sealed class PostRow
{
    public Guid Id { get; set; }
    public required string Slug { get; set; }
    public required string Title { get; set; }
    public required string Summary { get; set; }
    public required string Body { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
}
