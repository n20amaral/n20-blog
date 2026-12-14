using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Blog.Core;

/// <summary>
/// A post's address, as in /posts/{slug}: lowercase ASCII letters and digits in words joined by single hyphens.
/// </summary>
public readonly partial record struct Slug
{
    public const int MaxLength = 80;
    private const string Fallback = "post";

    public string Value { get; }

    private Slug(string value) => Value = value;

    /// <summary>"Olá, coração!" becomes "ola-coracao". A title with no usable letters becomes "post".</summary>
    public static Slug FromTitle(string title)
    {
        var words = new List<string>();
        var word = new StringBuilder();
        // FormD splits "ã" into "a" plus a combining tilde, which is then skipped.
        foreach (var c in title.Normalize(NormalizationForm.FormD).ToLowerInvariant())
        {
            if (char.IsAsciiLetterOrDigit(c))
            {
                word.Append(c);
            }
            else if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && word.Length > 0)
            {
                words.Add(word.ToString());
                word.Clear();
            }
        }
        if (word.Length > 0)
        {
            words.Add(word.ToString());
        }

        var slug = new StringBuilder();
        foreach (var w in words)
        {
            var extra = (slug.Length > 0 ? 1 : 0) + w.Length;
            if (slug.Length + extra > MaxLength)
            {
                break;
            }
            if (slug.Length > 0)
            {
                slug.Append('-');
            }
            slug.Append(w);
        }

        if (slug.Length == 0 && words.Count > 0)
        {
            slug.Append(words[0][..MaxLength]); // one word longer than the limit
        }
        return new Slug(slug.Length == 0 ? Fallback : slug.ToString());
    }

    public static bool TryParse(string? text, out Slug slug)
    {
        var valid = text is { Length: > 0 and <= MaxLength } && Shape().IsMatch(text);
        slug = valid ? new Slug(text!) : default;
        return valid;
    }

    public override string ToString() => Value;

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex Shape();
}
