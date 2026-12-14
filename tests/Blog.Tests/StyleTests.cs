namespace Blog.Tests;

/// <summary>The chosen design "C Column": white page, one centred column, IBM Plex Serif, red accents.</summary>
public class StyleTests
{
    private static readonly string WebRoot = Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "Blog.Web", "wwwroot");

    private static string Css => File.ReadAllText(Path.Combine(WebRoot, "app.css"));

    [Theory]
    [InlineData("IBMPlexSerif-Regular.woff2")]
    [InlineData("IBMPlexSerif-Italic.woff2")]
    [InlineData("IBMPlexSerif-SemiBold.woff2")]
    [InlineData("IBMPlexSans-Regular.woff2")]
    [InlineData("IBMPlexMono-Regular.woff2")]
    public void Fonts_are_served_by_the_app_itself(string file)
    {
        Assert.True(File.Exists(Path.Combine(WebRoot, "fonts", file)));
        Assert.Contains($"url(\"fonts/{file}\")", Css);
    }

    [Fact]
    public void The_column_design_tokens_are_in_the_stylesheet()
    {
        Assert.Contains("--accent: #b0412e;", Css);
        Assert.Contains("--paper: #ffffff;", Css);
        Assert.Contains("max-width: 42rem;", Css);
    }
}
