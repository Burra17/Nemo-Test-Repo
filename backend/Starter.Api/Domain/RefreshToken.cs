namespace Starter.Api.Domain;

/// <summary>
/// One refresh token in a chain. Only the SHA-256 hash is stored: if the database leaks, the tokens in it can't
/// be used. Every token from the same login shares a <see cref="FamilyId"/>, so a stolen token that shows up
/// again can revoke the whole chain.
/// </summary>
public sealed class RefreshToken
{
    public int Id { get; set; }

    public string UserId { get; set; } = string.Empty;

    public AppUser? User { get; set; }

    /// <summary>SHA-256 of the raw token, as hex. The raw token is only ever sent to the client, once.</summary>
    public string TokenHash { get; set; } = string.Empty;

    /// <summary>The chain: every token since one login.</summary>
    public Guid FamilyId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>
    /// When the chain ends: 7 days after the login, the same for every token in it. Rotating doesn't extend it,
    /// so a stolen chain can't be kept alive forever.
    /// </summary>
    public DateTimeOffset ExpiresAt { get; set; }

    /// <summary>Set when the token is swapped for a new pair. A used token that comes back means theft.</summary>
    public DateTimeOffset? UsedAt { get; set; }

    /// <summary>Set by logout, or when a used token comes back and the whole chain is revoked.</summary>
    public DateTimeOffset? RevokedAt { get; set; }
}
