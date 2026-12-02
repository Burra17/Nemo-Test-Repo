namespace Starter.Api.Features.Teams;

/// <summary>
/// Who is asking? The "team" claim in the token that JwtBearer has already verified (signature, issuer,
/// audience, lifetime). Never a header, a URL parameter or a field in the body: identity comes from something
/// the server itself has checked.
/// </summary>
public sealed class TeamContext(IHttpContextAccessor accessor)
{
    /// <summary>The slug of the team making the current request.</summary>
    public string Slug =>
        accessor.HttpContext?.User.FindFirst("team")?.Value
        ?? throw new InvalidOperationException("No team claim. Is the endpoint protected?");
}
