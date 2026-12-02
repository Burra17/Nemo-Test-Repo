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
}

/// <summary>
/// Starts the whole API against its own SQLite file, with its own signing key and a fake clock.
/// One factory per test class (IClassFixture) gives each class a fresh database.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"starter-auth-test-{Guid.NewGuid():N}.db");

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
        builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(Clock));
    }

    /// <summary>
    /// A client that has logged in for real through /api/auth/login, so the whole pipeline runs:
    /// password check, token, signature and lifetime.
    /// </summary>
    public async Task<HttpClient> LoggedInAs(string email)
    {
        var client = CreateClient();
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = TestUsers.Password });
        login.EnsureSuccessStatusCode();

        var body = await login.Content.ReadFromJsonAsync<LoginResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body!.AccessToken);
        return client;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_databasePath);
    }
}
