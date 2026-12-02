using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Starter.Api.Data;
using Starter.Api.Domain;

namespace Starter.Api.Features.Auth;

/// <summary>
/// Issues, rotates and revokes refresh tokens. Three rules: only a hash is stored, every use swaps the token for a
/// new one, and a used token that shows up again revokes the whole chain.
/// </summary>
public sealed class RefreshTokenService(AppDbContext db, TimeProvider time)
{
    /// <summary>How long a chain lives, counted from the login. Rotating does not extend it.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);

    /// <summary>Starts a new chain at login. Returns the raw token, which is never stored.</summary>
    public async Task<string> IssueAsync(string userId, CancellationToken cancellationToken)
    {
        var raw = Add(userId, Guid.NewGuid(), time.GetUtcNow().Add(Lifetime));
        await db.SaveChangesAsync(cancellationToken);
        return raw;
    }

    /// <summary>
    /// Swaps a refresh token for a new one in the same chain. Returns null for an unknown, expired, revoked or
    /// already used token, and the caller answers 401 the same way for all of them.
    /// </summary>
    public async Task<(string UserId, string RefreshToken)?> RotateAsync(string raw, CancellationToken cancellationToken)
    {
        var token = await FindAsync(raw, cancellationToken);
        if (token is null)
        {
            return null;
        }

        var now = time.GetUtcNow();
        if (token.UsedAt is not null)
        {
            // Someone has a copy of a token that was already swapped. We can't tell the thief from the user,
            // so the whole chain dies and both have to log in with a password again.
            await RevokeFamilyAsync(token.FamilyId, now, cancellationToken);
            return null;
        }

        if (token.RevokedAt is not null || now >= token.ExpiresAt)
        {
            return null;
        }

        token.UsedAt = now;
        var next = Add(token.UserId, token.FamilyId, token.ExpiresAt);
        await db.SaveChangesAsync(cancellationToken);
        return (token.UserId, next);
    }

    /// <summary>Logout: revokes the chain the token belongs to. An unknown token is simply ignored.</summary>
    public async Task RevokeAsync(string raw, CancellationToken cancellationToken)
    {
        var token = await FindAsync(raw, cancellationToken);
        if (token is not null)
        {
            await RevokeFamilyAsync(token.FamilyId, time.GetUtcNow(), cancellationToken);
        }
    }

    private string Add(string userId, Guid familyId, DateTimeOffset expiresAt)
    {
        // 32 random bytes: there is nothing to guess, so a fast hash like SHA-256 is enough here.
        // (A password is made up by a person, which is why passwords need the slow PasswordHasher.)
        var raw = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));
        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = userId,
            TokenHash = Hash(raw),
            FamilyId = familyId,
            CreatedAt = time.GetUtcNow(),
            ExpiresAt = expiresAt,
        });
        return raw;
    }

    private Task<RefreshToken?> FindAsync(string raw, CancellationToken cancellationToken)
    {
        var hash = Hash(raw);
        return db.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);
    }

    private async Task RevokeFamilyAsync(Guid familyId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var chain = await db.RefreshTokens.Where(t => t.FamilyId == familyId && t.RevokedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var token in chain)
        {
            token.RevokedAt = now;
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private static string Hash(string raw) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));
}
