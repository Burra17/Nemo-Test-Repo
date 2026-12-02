using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;

namespace Starter.Tests.Features.Auth;

/// <summary>Övning 13: ett tak för inloggningsförsök, för hela endpointen och inte bara ett konto.</summary>
public sealed class AuthRateLimitTests
{
    [Fact]
    public async Task The_sixth_login_attempt_within_a_minute_returns_429()
    {
        // Arrange: en egen app med den riktiga gränsen (5), så att testet inte delar räknare med andra
        using var baseFactory = new ApiFactory();
        using var factory = baseFactory.WithWebHostBuilder(b => b.UseSetting("RateLimiting:AuthPermitLimit", "5"));
        var client = factory.CreateClient();

        // Act: fem felaktiga inloggningar...
        for (var i = 0; i < 5; i++)
        {
            var attempt = await client.PostAsJsonAsync("/api/auth/login",
                new { email = TestUsers.SaljMember, password = "fel-losenord-123" });
            Assert.Equal(HttpStatusCode.Unauthorized, attempt.StatusCode);
        }

        // ...och en sjätte
        var sixth = await client.PostAsJsonAsync("/api/auth/login",
            new { email = TestUsers.SaljMember, password = "fel-losenord-123" });

        // Assert: 429, och svaret säger när det går att försöka igen
        Assert.Equal(HttpStatusCode.TooManyRequests, sixth.StatusCode);
        Assert.NotNull(sixth.Headers.RetryAfter);
    }
}
