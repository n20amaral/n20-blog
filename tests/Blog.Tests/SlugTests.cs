using Blog.Core;

namespace Blog.Tests;

/// <summary>A post's address: /posts/{slug}. Made from the title when a post is created, editable later.</summary>
public class SlugTests
{
    [Theory]
    [InlineData("Moving n20.space to the mini-PC cluster", "moving-n20-space-to-the-mini-pc-cluster")]
    [InlineData("  Why I keep my homelab in Git!  ", "why-i-keep-my-homelab-in-git")]
    [InlineData("Notes on Blazor -- without JavaScript", "notes-on-blazor-without-javascript")]
    [InlineData("Olá, coração em Lisboa", "ola-coracao-em-lisboa")]
    [InlineData("C# & .NET 10", "c-net-10")]
    public void A_title_becomes_a_lowercase_hyphenated_ascii_slug(string title, string expected)
    {
        Assert.Equal(expected, Slug.FromTitle(title).Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("!!!")]
    [InlineData("日本語")]
    public void A_title_without_letters_or_digits_still_gets_a_slug(string title)
    {
        Assert.Equal("post", Slug.FromTitle(title).Value);
    }

    [Fact]
    public void A_long_title_is_cut_at_a_word_boundary_within_80_characters()
    {
        var slug = Slug.FromTitle(string.Join(' ', Enumerable.Repeat("homelab", 20)));

        Assert.True(slug.Value.Length <= 80);
        Assert.EndsWith("homelab", slug.Value);
    }

    [Theory]
    [InlineData("hello-world")]
    [InlineData("2026-review")]
    [InlineData("a")]
    public void Valid_slugs_parse(string text)
    {
        Assert.True(Slug.TryParse(text, out var slug));
        Assert.Equal(text, slug.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Hello")]
    [InlineData("-hello")]
    [InlineData("hello-")]
    [InlineData("hello--world")]
    [InlineData("hello world")]
    [InlineData("héllo")]
    public void Anything_else_is_rejected(string? text)
    {
        Assert.False(Slug.TryParse(text, out _));
    }
}
