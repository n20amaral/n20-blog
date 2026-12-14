using Microsoft.AspNetCore.Authorization;

namespace Blog.Web.Auth;

public sealed class BlogOptions
{
    public const string Section = "Blog";

    /// <summary>Emails allowed to publish. Cloudflare Access decides who reaches /admin; this decides who may write.</summary>
    public string[] Owners { get; set; } = [];
}

public static class Policies
{
    public const string Owner = "Owner";
}

public static class OwnerAccessExtensions
{
    public static IServiceCollection AddOwnerAccess(this IServiceCollection services) =>
        throw new NotImplementedException();
}
