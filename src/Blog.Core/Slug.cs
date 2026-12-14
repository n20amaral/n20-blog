namespace Blog.Core;

public readonly record struct Slug
{
    public string Value { get; }

    private Slug(string value) => Value = value;

    public static Slug FromTitle(string title) => throw new NotImplementedException();

    public static bool TryParse(string? text, out Slug slug) => throw new NotImplementedException();

    public override string ToString() => Value;
}
