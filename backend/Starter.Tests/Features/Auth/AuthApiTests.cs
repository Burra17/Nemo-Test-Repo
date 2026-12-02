using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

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

    [Fact]
    public async Task Register_with_extra_role_and_team_fields_still_gives_a_member_in_the_invite_codes_team()
    {
        // Arrange: en egen e-post, och en angripare som försöker välja roll och team själv
        const string email = "smart@salj.test";

        // Act: registrera med Säljs kod, men med extra fält som pekar på Ekonomi och TeamLead
        var register = await _client.PostAsJsonAsync("/api/auth/register", new
        {
            email,
            password = TestUsers.Password,
            inviteCode = "SALJ-2026",
            role = "TeamLead",
            teamId = 2,
            team = "ekonomi",
        });

        // Assert: registreringen lyckas, men servern ignorerar de extra fälten och bestämmer team och roll utifrån koden
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);
        var token = new JsonWebTokenHandler().ReadJsonWebToken(await LoginAsync(email));
        Assert.Equal("Member", token.GetClaim("role").Value);
        Assert.Equal("salj", token.GetClaim("team").Value);
    }

    [Fact]
    public async Task Me_without_token_returns_401()
    {
        var response = await _client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_returns_the_team_and_role_from_the_token()
    {
        // Arrange: en riktig, oförändrad token
        var accessToken = await LoginAsync(TestUsers.SaljMember);

        // Act
        var response = await GetMeAsync(accessToken);

        // Assert: servern läser team och roll ur token
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var me = await response.Content.ReadFromJsonAsync<MeResponse>();
        Assert.Equal("Member", me!.Role);
        Assert.Equal("salj", me.Team);
    }

    [Fact]
    public async Task Me_with_a_tampered_token_returns_401()
    {
        // Arrange: samma token som ovan ger 200, men nu byter vi roll i payloaden och behåller den gamla signaturen.
        // Precis det man gör för hand på jwt.io i Övning 2.
        var accessToken = await LoginAsync(TestUsers.SaljMember);
        var tampered = Tamper(accessToken, "\"role\":\"Member\"", "\"role\":\"TeamLead\"");

        // Act
        var response = await GetMeAsync(tampered);

        // Assert: signaturen stämmer inte längre med innehållet
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_with_an_expired_token_returns_401()
    {
        // Arrange: en riktig token, och sedan går tiden. 16 minuter: 15 minuters livstid + 30 s ClockSkew,
        // med marginal. Exakt 15 minuter skulle fortfarande godkännas tack vare ClockSkew.
        var accessToken = await LoginAsync(TestUsers.SaljMember);
        factory.Clock.Advance(TimeSpan.FromMinutes(16));

        // Act
        var response = await GetMeAsync(accessToken);

        // Assert: utgånget passerkort
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task<string> LoginAsync(string email)
    {
        var response = await _client.PostAsJsonAsync("/api/auth/login",
            new { email, password = TestUsers.Password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<LoginResponse>();
        return body!.AccessToken;
    }

    private async Task<HttpResponseMessage> GetMeAsync(string accessToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return await _client.SendAsync(request);
    }

    /// <summary>
    /// Change text in the payload (the middle part), keep header and signature. The payload is only base64url,
    /// so anyone can do this without the key. What they cannot do is make a new signature that matches.
    /// </summary>
    private static string Tamper(string token, string from, string to)
    {
        var parts = token.Split('.');
        var payload = Base64UrlEncoder.Decode(parts[1]);
        Assert.Contains(from, payload); // otherwise the test would send an unchanged token and prove nothing
        parts[1] = Base64UrlEncoder.Encode(payload.Replace(from, to));
        return string.Join('.', parts);
    }

    /// <summary>The JSON the client sees. Defined here, so the test checks the contract and not our own class.</summary>
    private sealed record LoginResponse(string AccessToken, DateTimeOffset ExpiresAt);

    private sealed record MeResponse(string UserId, string Role, string Team);
}
