using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Starter.Tests.Features.Auth;

/// <summary>
/// Övning 4: utan en riktig signeringsnyckel ska appen vägra starta. Ett tydligt fel på din egen dator
/// är bättre än en app som startar utan skydd.
/// </summary>
public sealed class JwtKeyStartupTests
{
    [Theory]
    [InlineData("")] // nyckeln saknas, som i en ny klon av repot
    [InlineData("0123456789abcdef0123456789abcde")] // 31 byte, en för kort
    public void App_refuses_to_start_without_a_long_enough_key(string key)
    {
        using var factory = new KeyFactory(key);

        // Act: CreateClient startar appen
        var error = Assert.ThrowsAny<Exception>(() => factory.CreateClient());

        // Assert: felet säger vad som är fel och hur man lagar det
        Assert.Contains("Jwt:Key", error.ToString());
    }

    [Fact]
    public async Task App_starts_with_a_key_of_exactly_32_bytes()
    {
        // Gränsvärdet: 32 byte är minimum för HS256, så det ska räcka
        using var factory = new KeyFactory("0123456789abcdef0123456789abcdef");

        var response = await factory.CreateClient().GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private sealed class KeyFactory(string key) : WebApplicationFactory<Program>
    {
        private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"starter-key-test-{Guid.NewGuid():N}.db");

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            // "Testing", not Development: user-secrets are only read in Development, so the key on your
            // own machine can't make this test pass by accident.
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:Default", $"Data Source={_databasePath}");
            builder.UseSetting("Jwt:Key", key);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            File.Delete(_databasePath);
        }
    }
}
