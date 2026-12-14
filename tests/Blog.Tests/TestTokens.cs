using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;

namespace Blog.Tests;

/// <summary>Tokens shaped like the one Cloudflare Access puts in Cf-Access-Jwt-Assertion, signed by test keys.</summary>
public static class TestTokens
{
    public const string TeamDomain = "https://n20-test.cloudflareaccess.com";
    public const string Audience = "test-aud-tag";
    public const string OwnerEmail = "owner@example.com";

    public static readonly RsaSecurityKey SigningKey = NewKey("test-kid");
    public static readonly RsaSecurityKey OtherKey = NewKey("other-kid");

    private static RsaSecurityKey NewKey(string kid) => new(RSA.Create(2048)) { KeyId = kid };

    public static string Create(
        string email = OwnerEmail,
        string? audience = null,
        string? issuer = null,
        DateTime? expires = null,
        SecurityKey? key = null)
    {
        var now = DateTime.UtcNow;
        return new Microsoft.IdentityModel.JsonWebTokens.JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer ?? TeamDomain,
            Audience = audience ?? Audience,
            IssuedAt = now.AddMinutes(-10),
            NotBefore = now.AddMinutes(-10),
            Expires = expires ?? now.AddHours(1),
            Claims = new Dictionary<string, object> { ["email"] = email, ["type"] = "app" },
            SigningCredentials = new SigningCredentials(key ?? SigningKey, SecurityAlgorithms.RsaSha256),
        });
    }
}
