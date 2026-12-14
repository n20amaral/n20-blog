using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Blog.Core;

/// <summary>Turns a post's Markdown into HTML on the server, so readers download no script.</summary>
public static class PostMarkdown
{
    private const int WordsPerMinute = 200;

    // Tables, ~~strikethrough~~, heading ids and bare URLs as links. DisableHtml shows raw HTML as text:
    // a pasted snippet never becomes markup on the public site.
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UsePipeTables()
        .UseEmphasisExtras()
        .UseAutoIdentifiers()
        .UseAutoLinks()
        .DisableHtml()
        .Build();

    private static readonly string[] SafeSchemes = ["http", "https", "mailto"];

    public static string ToHtml(string markdown)
    {
        var document = Markdown.Parse(markdown, Pipeline);
        foreach (var link in document.Descendants<LinkInline>())
        {
            if (!IsSafe(link.Url))
            {
                link.Url = "#";
            }
        }
        foreach (var link in document.Descendants<AutolinkInline>())
        {
            if (!IsSafe(link.Url))
            {
                link.Url = "#";
            }
        }
        return document.ToHtml(Pipeline);
    }

    /// <summary>Words at 200 a minute, rounded up, never less than one minute.</summary>
    public static int ReadingMinutes(string markdown)
    {
        var text = Markdown.ToPlainText(markdown, Pipeline);
        var words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Count(w => w.Any(char.IsLetterOrDigit));
        return Math.Max(1, (words + WordsPerMinute - 1) / WordsPerMinute);
    }

    /// <summary>Relative links and http(s)/mailto only; javascript:, data: and the like become "#".</summary>
    private static bool IsSafe(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return true;
        }
        var trimmed = url.Trim();
        var colon = trimmed.IndexOf(':');
        var firstSeparator = trimmed.IndexOfAny(['/', '?', '#']);
        if (colon < 0 || (firstSeparator >= 0 && firstSeparator < colon))
        {
            return true; // no scheme: relative link such as /posts/x or #heading
        }
        var scheme = trimmed[..colon];
        return SafeSchemes.Contains(scheme, StringComparer.OrdinalIgnoreCase);
    }
}
