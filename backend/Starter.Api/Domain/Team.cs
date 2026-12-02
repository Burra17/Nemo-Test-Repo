namespace Starter.Api.Domain;

/// <summary>
/// A team that uses the app. Since week 4 the caller's team comes from the "team" claim in the verified token
/// (in week 3 it was the <c>X-Team</c> header, which the caller could set to anything).
/// </summary>
public sealed class Team
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>The identifier in the token's team claim, e.g. <c>ekonomi</c>.</summary>
    public string Slug { get; set; } = string.Empty;

    /// <summary>
    /// The code a new user enters when registering. The server decides the team from the code,
    /// so nobody can pick a team themselves.
    /// </summary>
    public string InviteCode { get; set; } = string.Empty;
}
