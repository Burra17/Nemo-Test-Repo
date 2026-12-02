using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Starter.Api.Features.Auth;

namespace Starter.Tests;

/// <summary>Seeded test users. The password only exists in the tests, never in appsettings.json.</summary>
public static class TestUsers
{
    public const string Password = "test-password-only-for-tests";

    /// <summary>TeamLead in Sälj.</summary>
    public const string SaljLead = "lead@salj.test";

    /// <summary>Member in Sälj.</summary>
    public const string SaljMember = "anna@salj.test";

    /// <summary>TeamLead in Ekonomi.</summary>
    public const string EkonomiLead = "lead@ekonomi.test";

    /// <summary>Member in Ekonomi.</summary>
    public const string EkonomiMember = "olle@ekonomi.test";

    /// <summary>
    /// The TeamLead of a team. The week 3 tests use leads, so "another team's todo gives 404" is proven
    /// for the strongest role too.
    /// </summary>
    public static string LeadOf(string team) => team switch
    {
        "salj" => SaljLead,
        "ekonomi" => EkonomiLead,
        _ => throw new ArgumentOutOfRangeException(nameof(team), team, "No seeded test user in that team."),
    };
}

/// <summary>
/// Starts the whole API against its own SQLite file, with its own signing key and a fake clock.
/// One factory per test class (IClassFixture) gives each class a fresh database.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"starter-test-{Guid.NewGuid():N}.db");

    // Noon UTC, so the Swedish date and the UTC date are the same day in these tests.
    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 11, 16, 12, 0, 0, TimeSpan.Zero));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", $"Data Source={_databasePath}");
        builder.UseSetting("Jwt:Key", "test-key-only-for-tests-0123456789abcdef");
        builder.UseSetting("Jwt:Issuer", "starter-tests");
        builder.UseSetting("Jwt:Audience", "starter-tests");
        builder.UseSetting("Seed:Password", TestUsers.Password);
        // The tests log in many times a minute. AuthRateLimitTests sets the real limit (5) itself.
        builder.UseSetting("RateLimiting:AuthPermitLimit", "1000");
        builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(Clock));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_databasePath);
    }
}

/// <summary>Ways for a test to become someone. Work on every factory, also the ones with special settings.</summary>
public static class TestLogin
{
    /// <summary>
    /// A client that has logged in for real through /api/auth/login, so the whole pipeline runs:
    /// password check, token, signature and lifetime.
    /// </summary>
    public static async Task<HttpClient> LoggedInAs(this WebApplicationFactory<Program> factory, string email)
    {
        var client = factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = TestUsers.Password });
        login.EnsureSuccessStatusCode();

        var body = await login.Content.ReadFromJsonAsync<LoginResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body!.AccessToken);
        return client;
    }

    /// <summary>
    /// A client with a token signed by the app's own <see cref="TokenIssuer"/>, for apps without seeded users
    /// (Production). Use <see cref="LoggedInAs"/> whenever there is a user to log in as.
    /// </summary>
    public static HttpClient WithTokenFor(this WebApplicationFactory<Program> factory, string role, string team)
    {
        var (accessToken, _) = factory.Services.GetRequiredService<TokenIssuer>().CreateToken("test-user", role, team);
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }
}
