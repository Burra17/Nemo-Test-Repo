namespace Starter.Api.Features.Auth;

/// <summary>
/// What a new user sends. No team and no role: the server decides the team from the invite code,
/// and everyone starts as Member.
/// </summary>
public sealed record RegisterRequest(string Email, string Password, string InviteCode);

public sealed record LoginRequest(string Email, string Password);

/// <summary>
/// A short access token (15 min, sent with every call) and a long refresh token (only for /api/auth/refresh).
/// The raw refresh token exists only here, once; the server keeps just its hash.
/// </summary>
public sealed record LoginResponse(string AccessToken, DateTimeOffset ExpiresAt, string RefreshToken);

/// <summary>Body for /api/auth/refresh and /api/auth/logout.</summary>
public sealed record RefreshRequest(string RefreshToken);

public sealed record MeResponse(string UserId, string Role, string Team);
