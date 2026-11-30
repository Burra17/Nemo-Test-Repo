using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Starter.Api.Features.Auth;

/// <summary>Writes the signed "pass card": who you are (sub), your role and your team, valid for 15 minutes.</summary>
public sealed class TokenIssuer(IOptions<JwtOptions> options, TimeProvider time)
{
    private readonly JwtOptions _options = options.Value;

    public (string AccessToken, DateTimeOffset ExpiresAt) CreateToken(string userId, string role, string teamSlug)
    {
        var now = time.GetUtcNow();
        var expiresAt = now.Add(JwtOptions.Lifetime);
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.Key));

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _options.Issuer,
            Audience = _options.Audience,
            Subject = new ClaimsIdentity(
            [
                new Claim("sub", userId),
                new Claim("role", role),
                new Claim("team", teamSlug),
            ]),

            // All three times from the same clock. Otherwise the library uses the real clock for
            // "issued at" and "not before", which breaks as soon as the app runs with another TimeProvider.
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256),
        };

        return (new JsonWebTokenHandler().CreateToken(descriptor), expiresAt);
    }
}
