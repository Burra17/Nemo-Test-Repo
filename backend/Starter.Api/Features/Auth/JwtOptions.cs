namespace Starter.Api.Features.Auth;

/// <summary>
/// Settings for signing tokens, bound from the "Jwt" section. Issuer and Audience are not secret and live in
/// appsettings.json. <see cref="Key"/> is the app's most important secret and is set with dotnet user-secrets.
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Key { get; set; } = string.Empty;

    public string Issuer { get; set; } = string.Empty;

    public string Audience { get; set; } = string.Empty;

    /// <summary>HS256 needs at least 256 bits (32 bytes) of key.</summary>
    public const int MinimumKeyBytes = 32;

    /// <summary>How long an access token is valid.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);
}
