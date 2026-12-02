using Microsoft.AspNetCore.Identity;
using Starter.Api.Domain;

namespace Starter.Api.Data;

/// <summary>
/// Creates the roles and a few local users at startup. Users go through <see cref="UserManager{TUser}"/>,
/// so their passwords are hashed exactly like a real registration. The password comes from configuration
/// (<c>Seed:Password</c>, set with dotnet user-secrets), never from the repository.
/// </summary>
public static class UserSeed
{
    private static readonly (string Email, int TeamId, string Role)[] Users =
    [
        ("lead@salj.test", 1, Roles.TeamLead),
        ("anna@salj.test", 1, Roles.Member),
        ("lead@ekonomi.test", 2, Roles.TeamLead),
        ("olle@ekonomi.test", 2, Roles.Member),
    ];

    public static async Task ApplyAsync(IServiceProvider services, IConfiguration configuration, ILogger logger)
    {
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in Roles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        var password = configuration["Seed:Password"];
        if (string.IsNullOrEmpty(password))
        {
            logger.LogWarning("Seed:Password is not set, so no local users were created. Set it with dotnet user-secrets.");
            return;
        }

        var userManager = services.GetRequiredService<UserManager<AppUser>>();
        foreach (var (email, teamId, role) in Users)
        {
            if (await userManager.FindByEmailAsync(email) is not null)
            {
                continue;
            }

            var user = new AppUser { UserName = email, Email = email, TeamId = teamId };
            var created = await userManager.CreateAsync(user, password);
            if (!created.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Could not seed {email}: {string.Join(" ", created.Errors.Select(e => e.Description))}");
            }

            await userManager.AddToRoleAsync(user, role);
        }
    }
}
