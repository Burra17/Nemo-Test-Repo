using System.Net;
using System.Net.Http.Json;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Starter.Tests.Features.Auth;

/// <summary>Övning 3: register och login. Vem är du, och vad står det i ditt passerkort?</summary>
public sealed class AuthApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Login_with_correct_password_returns_a_token_with_sub_role_and_team()
    {
        // Act: logga in som den seedade TeamLeaden i Sälj
        var response = await _client.PostAsJsonAsync("/api/auth/login",
            new { email = TestUsers.SaljLead, password = TestUsers.Password });

        // Assert: 200 och en token vars innehåll stämmer, inte bara att det kom en sträng
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<LoginResponse>();
        var token = new JsonWebTokenHandler().ReadJsonWebToken(body!.AccessToken);

        Assert.False(string.IsNullOrEmpty(token.GetClaim("sub").Value));
        Assert.Equal("TeamLead", token.GetClaim("role").Value);
        Assert.Equal("salj", token.GetClaim("team").Value);
    }

    [Fact]
    public async Task Wrong_password_and_unknown_email_give_the_same_401()
    {
        // Act: känd e-post med fel lösenord, och okänd e-post med "rätt" lösenord
        var wrongPassword = await _client.PostAsJsonAsync("/api/auth/login",
            new { email = TestUsers.SaljLead, password = "wrongPassword1" });

        var unknownEmail = await _client.PostAsJsonAsync("/api/auth/login",
            new { email = "nobody@salj.test", password = TestUsers.Password });

        // Assert: båda nekas...
        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownEmail.StatusCode);

        // ...och svaren går inte att skilja åt, så ingen kan lista ut vilka e-postadresser som finns
        Assert.Equal(
            await wrongPassword.Content.ReadAsStringAsync(),
            await unknownEmail.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Token_expires_after_15_minutes()
    {
        // Arrange: den falska klockan står still, så "nu" är exakt samma under hela testet
        var expected = factory.Clock.GetUtcNow().AddMinutes(15);

        // Act: logga in
        var response = await _client.PostAsJsonAsync("/api/auth/login",
            new { email = TestUsers.SaljMember, password = TestUsers.Password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<LoginResponse>();
        var token = new JsonWebTokenHandler().ReadJsonWebToken(body!.AccessToken);

        // Assert: både svaret och själva token säger 15 minuter
        Assert.Equal(expected, body.ExpiresAt);
        Assert.Equal(expected.UtcDateTime, token.ValidTo);
    }

    [Fact]
    public async Task Register_with_invite_code_creates_a_member_in_that_team()
    {
        // Arrange: en e-post som bara det här testet använder (alla tester i klassen delar databas)
        const string email = "ny@salj.test";

        // Act 1: registrera med Säljs inbjudningskod
        var register = await _client.PostAsJsonAsync("/api/auth/register",
            new { email, password = TestUsers.Password, inviteCode = "SALJ-2026" });

        Assert.True(register.IsSuccessStatusCode, $"Registreringen misslyckades: {register.StatusCode}");

        // Act 2: logga in som den nya användaren
        var login = await _client.PostAsJsonAsync("/api/auth/login",
            new { email, password = TestUsers.Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var body = await login.Content.ReadFromJsonAsync<LoginResponse>();
        var token = new JsonWebTokenHandler().ReadJsonWebToken(body!.AccessToken);

        // Assert: servern bestämde team och roll, utifrån koden
        Assert.Equal("Member", token.GetClaim("role").Value);
        Assert.Equal("salj", token.GetClaim("team").Value);
    }

    [Fact]
    public async Task Register_with_unknown_invite_code_is_rejected()
    {
        // Arrange: en egen e-post, och en kod som inget team har
        const string email = "utan-kod@salj.test";

        // Act: försök registrera
        var register = await _client.PostAsJsonAsync("/api/auth/register",
            new { email, password = TestUsers.Password, inviteCode = "FINNS-INTE" });

        // Assert: nekad...
        Assert.Equal(HttpStatusCode.BadRequest, register.StatusCode);

        // ...och ingen användare skapades: inloggningen ska misslyckas
        var login = await _client.PostAsJsonAsync("/api/auth/login",
            new { email, password = TestUsers.Password });
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
    }

    /// <summary>The JSON the client sees. Defined here, so the test checks the contract and not our own class.</summary>
    private sealed record LoginResponse(string AccessToken, DateTimeOffset ExpiresAt);
}
