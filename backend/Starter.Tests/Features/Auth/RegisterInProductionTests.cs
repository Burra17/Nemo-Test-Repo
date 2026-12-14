using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.IdentityModel.JsonWebTokens;
using Starter.Api.Features.Auth;

namespace Starter.Tests.Features.Auth;

/// <summary>
/// Vecka 6: på servern kör API:t som Production, och där körs ingen seeder med testanvändare.
/// Registreringen gav 500 ("Role MEMBER does not exist"), eftersom rollerna bara skapades av seedern.
/// De andra testerna kör som Testing, där seedern körs, så de märkte inget.
/// </summary>
public sealed class RegisterInProductionTests(RegisterInProductionTests.ProductionFactory factory) :
    IClassFixture<RegisterInProductionTests.ProductionFactory>
{
    [Fact]
    public async Task Register_in_production_creates_a_member_who_can_log_in()
    {
        var client = factory.CreateClient();
        var user = new { email = "ny@salj.test", password = "ett-langt-testlosenord" };

        // Act: registrera med Säljs inbjudningskod, i en app utan seedade användare
        var register = await client.PostAsJsonAsync("/api/auth/register",
            new { user.email, user.password, inviteCode = "SALJ-2026" });

        // Assert: registreringen lyckas...
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);

        // ...och användaren kan logga in och har fått rollen Member, inte bara en rad i tabellen
        var login = await client.PostAsJsonAsync("/api/auth/login", user);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var body = await login.Content.ReadFromJsonAsync<LoginResponse>();
        var token = new JsonWebTokenHandler().ReadJsonWebToken(body!.AccessToken);
        Assert.Equal("Member", token.GetClaim("role").Value);
    }

    public sealed class ProductionFactory : WebApplicationFactory<Program>
    {
        private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"starter-test-{Guid.NewGuid():N}.db");

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            // Som i containern: Production och inget Seed:Password
            builder.UseEnvironment("Production");
            builder.UseSetting("ConnectionStrings:Default", $"Data Source={_databasePath}");
            builder.UseSetting("Jwt:Key", "test-key-only-for-tests-0123456789abcdef");
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            File.Delete(_databasePath);
        }
    }
}
