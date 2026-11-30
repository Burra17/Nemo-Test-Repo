using Microsoft.AspNetCore.Identity;

namespace Starter.Api.Domain;

/// <summary>
/// A person who logs in. Identity takes care of e-mail, password hash and lockout;
/// we add the one thing the app needs: which team the user belongs to.
/// </summary>
public sealed class AppUser : IdentityUser
{
    public int TeamId { get; set; }

    public Team? Team { get; set; }
}
