using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Starter.Api.Data;
using Starter.Api.Domain;

namespace Starter.Api.Features.Auth;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(UserManager<AppUser> users, AppDbContext db, TokenIssuer tokens) : ControllerBase
{
    /// <summary>
    /// The same answer for unknown e-mail, wrong password and locked account, so nobody can find out which
    /// e-mail addresses exist. A plain object, not ProblemDetails: ProblemDetails adds a traceId that differs
    /// on every request.
    /// </summary>
    private static readonly object LoginFailed = new { message = "Fel e-post eller lösenord." };

    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequest request)
    {
        var team = await db.Teams.SingleOrDefaultAsync(t => t.InviteCode == request.InviteCode);
        if (team is null)
        {
            ModelState.AddModelError(nameof(request.InviteCode), "Okänd inbjudningskod.");
            return ValidationProblem(ModelState);
        }

        var user = new AppUser { UserName = request.Email, Email = request.Email, TeamId = team.Id };
        var created = await users.CreateAsync(user, request.Password);
        if (!created.Succeeded)
        {
            foreach (var error in created.Errors)
            {
                ModelState.AddModelError(error.Code, error.Description);
            }

            return ValidationProblem(ModelState);
        }

        // The role is never taken from the request.
        await users.AddToRoleAsync(user, Roles.Member);
        return Ok();
    }

    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var user = await users.FindByEmailAsync(request.Email);
        if (user is null || await users.IsLockedOutAsync(user))
        {
            return Unauthorized(LoginFailed);
        }

        if (!await users.CheckPasswordAsync(user, request.Password))
        {
            // Counts towards Identity's lockout (5 attempts, see Program.cs).
            await users.AccessFailedAsync(user);
            return Unauthorized(LoginFailed);
        }

        await users.ResetAccessFailedCountAsync(user);

        var role = (await users.GetRolesAsync(user)).SingleOrDefault() ?? Roles.Member;
        var teamSlug = await db.Teams.Where(t => t.Id == user.TeamId).Select(t => t.Slug).SingleAsync();
        var (accessToken, expiresAt) = tokens.CreateToken(user.Id, role, teamSlug);

        return Ok(new LoginResponse(accessToken, expiresAt));
    }

    /// <summary>
    /// Who am I? Everything comes from the token that JwtBearer has already checked (signature, issuer,
    /// audience, lifetime). The database is not asked, and no header is trusted.
    /// </summary>
    [HttpGet("me")] // protected by the fallback policy, like everything that doesn't say [AllowAnonymous]
    public ActionResult<MeResponse> Me() => new MeResponse(
        User.FindFirstValue("sub")!,
        User.FindFirstValue("role")!,
        User.FindFirstValue("team")!);
}
