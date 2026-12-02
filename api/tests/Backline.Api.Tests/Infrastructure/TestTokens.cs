using System.Security.Cryptography;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Backline.Api.Tests.Infrastructure;

/// <summary>Mints JWTs the test host accepts (or, on purpose, rejects: F-10).</summary>
public static class TestTokens
{
    public const string Issuer = "backline-tests";
    public const string Audience = "backline";

    public static SecurityKey SigningKey { get; } = NewKey();

    public static SecurityKey NewKey() => new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(32));

    public static TokenValidationParameters ValidationParameters() => new()
    {
        ValidIssuer = Issuer,
        ValidAudience = Audience,
        IssuerSigningKey = SigningKey,
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
    };

    /// <summary>
    /// A token for <paramref name="sub"/>. Lifetime uses the real clock, not the fake one (F-10).
    /// Defaults: valid for an hour, signed with <see cref="SigningKey"/>, audience <see cref="Audience"/>.
    /// </summary>
    public static string Create(
        string sub,
        DateTimeOffset? expires = null,
        SecurityKey? signingKey = null,
        string audience = Audience)
    {
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = audience,
            Claims = new Dictionary<string, object> { [JwtRegisteredClaimNames.Sub] = sub },
            NotBefore = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            IssuedAt = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            Expires = (expires ?? DateTimeOffset.UtcNow.AddHours(1)).UtcDateTime,
            SigningCredentials = new SigningCredentials(signingKey ?? SigningKey, SecurityAlgorithms.HmacSha256),
        };
        return new JsonWebTokenHandler().CreateToken(descriptor);
    }
}
