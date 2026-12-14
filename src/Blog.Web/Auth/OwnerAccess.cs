using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Blog.Web.Auth;

public sealed class BlogOptions
{
    public const string Section = "Blog";

    /// <summary>Emails allowed to publish. Cloudflare Access decides who reaches /admin; this decides who may write.</summary>
    public string[] Owners { get; set; } = [];

    /// <summary>Where readers find the blog, e.g. https://blog.n20.space/. Logging out returns there.</summary>
    public string? PublicUrl { get; set; }
}

public static class Policies
{
    /// <summary>A valid Cloudflare Access token whose email is in Blog:Owners.</summary>
    public const string Owner = "Owner";
}

public static class OwnerAccessExtensions
{
    /// <summary>
    /// Validates the JWT Cloudflare Access adds in Cf-Access-Jwt-Assertion (adapted from n20-pad, which protects
    /// everything; here only endpoints that ask for <see cref="Policies.Owner"/> are protected).
    /// </summary>
    public static IServiceCollection AddOwnerAccess(this IServiceCollection services)
    {
        services.AddOptions<CloudflareAccessOptions>()
            .BindConfiguration(CloudflareAccessOptions.Section)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddOptions<BlogOptions>().BindConfiguration(BlogOptions.Section);

        services.AddAuthentication(CloudflareAccessDefaults.AuthenticationScheme)
            .AddJwtBearer(CloudflareAccessDefaults.AuthenticationScheme, _ => { });

        services.AddOptions<JwtBearerOptions>(CloudflareAccessDefaults.AuthenticationScheme)
            .Configure<IOptions<CloudflareAccessOptions>>((o, access) =>
            {
                var cf = access.Value;
                o.MapInboundClaims = false;
                o.ConfigurationManager = new ConfigurationManager<OpenIdConnectConfiguration>(
                    cf.CertsUrl, new CloudflareAccessKeysRetriever(), new HttpDocumentRetriever());
                o.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = cf.TeamDomain.TrimEnd('/'),
                    ValidAudience = cf.Audience,
                    ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
                    NameClaimType = "email",
                };
                o.Events = new JwtBearerEvents
                {
                    OnMessageReceived = ctx =>
                    {
                        ctx.Token = ctx.Request.Headers[CloudflareAccessDefaults.HeaderName].FirstOrDefault();
                        return Task.CompletedTask;
                    },
                };
            });

        services.AddSingleton<IAuthorizationHandler, OwnerHandler>();
        services.AddAuthorizationBuilder()
            .AddPolicy(Policies.Owner, p => p.RequireAuthenticatedUser().AddRequirements(new OwnerRequirement()));
        return services;
    }

    private sealed class OwnerRequirement : IAuthorizationRequirement;

    private sealed class OwnerHandler(IOptionsMonitor<BlogOptions> blog) : AuthorizationHandler<OwnerRequirement>
    {
        protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, OwnerRequirement requirement)
        {
            var email = context.User.Identity?.Name;
            if (email is not null && blog.CurrentValue.Owners.Contains(email, StringComparer.OrdinalIgnoreCase))
            {
                context.Succeed(requirement);
            }
            return Task.CompletedTask;
        }
    }
}
