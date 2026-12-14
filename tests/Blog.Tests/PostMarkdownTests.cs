using Blog.Core;

namespace Blog.Tests;

/// <summary>Posts are written in Markdown and turned into HTML on the server: readers download no script.</summary>
public class PostMarkdownTests
{
    [Fact]
    public void Headings_paragraphs_emphasis_and_links_become_html()
    {
        var html = PostMarkdown.ToHtml("## Title\n\nSome *emphasis* and a [link](https://n20.space).");

        Assert.Contains("<h2", html);
        Assert.Contains(">Title</h2>", html);
        Assert.Contains("<em>emphasis</em>", html);
        Assert.Contains("<a href=\"https://n20.space\">link</a>", html);
    }

    [Fact]
    public void Fenced_code_keeps_its_text_escaped()
    {
        var html = PostMarkdown.ToHtml("```yaml\nkey: <value>\n```");

        Assert.Contains("<pre><code class=\"language-yaml\">key: &lt;value&gt;", html);
    }

    [Fact]
    public void Tables_and_strikethrough_work()
    {
        var html = PostMarkdown.ToHtml("| a | b |\n|---|---|\n| 1 | 2 |\n\n~~old~~");

        Assert.Contains("<table>", html);
        Assert.Contains("<del>old</del>", html);
    }

    [Fact]
    public void Raw_html_is_shown_as_text_not_run()
    {
        // Only the owner writes posts, but a pasted snippet must never become a script on the public site.
        var html = PostMarkdown.ToHtml("<script>alert(1)</script>\n\nHi <img src=x onerror=alert(1)>");

        Assert.DoesNotContain("<script>", html);
        Assert.DoesNotContain("<img", html);
        Assert.Contains("&lt;script&gt;", html);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("JaVaScRiPt:alert(1)")]
    [InlineData("data:text/html;base64,PHNjcmlwdD4=")]
    public void Script_links_are_dropped(string url)
    {
        var html = PostMarkdown.ToHtml($"[click]({url})");

        Assert.DoesNotContain("href=\"" + url, html, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(150, 1)]
    [InlineData(200, 1)]
    [InlineData(201, 2)]
    [InlineData(1000, 5)]
    public void Reading_time_is_words_at_200_a_minute_rounded_up_and_at_least_one(int words, int minutes)
    {
        var markdown = string.Join(' ', Enumerable.Repeat("word", words));

        Assert.Equal(minutes, PostMarkdown.ReadingMinutes(markdown));
    }

    [Fact]
    public void Reading_time_counts_words_not_markdown_symbols()
    {
        Assert.Equal(1, PostMarkdown.ReadingMinutes("## a\n\n- b\n- c\n\n```\nd\n```"));
    }
}
