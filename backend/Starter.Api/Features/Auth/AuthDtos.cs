namespace Starter.Api.Features.Auth;

/// <summary>
/// What a new user sends. No team and no role: the server decides the team from the invite code,
/// and everyone starts as Member.
/// </summary>
public sealed record RegisterRequest(string Email, string Password, string InviteCode);

public sealed record LoginRequest(string Email, string Password);

public sealed record LoginResponse(string AccessToken, DateTimeOffset ExpiresAt);

public sealed record MeResponse(string UserId, string Role, string Team);
