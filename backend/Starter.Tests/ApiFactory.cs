using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Starter.Tests;

/// <summary>Seeded test users. The password only exists in the tests, never in appsettings.json.</summary>
public static class TestUsers
{
    public const string Password = "test-password-only-for-tests";

    /// <summary>TeamLead in Sälj.</summary>
    public const string SaljLead = "lead@salj.test";

    /// <summary>Member in Sälj.</summary>
    public const string SaljMember = "anna@salj.test";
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

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_databasePath);
    }
}
