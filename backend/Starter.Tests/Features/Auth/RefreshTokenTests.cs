using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Starter.Tests.Features.Auth;

/// <summary>Övning 12: refresh tokens som roteras. En använd token som dyker upp igen återkallar hela kedjan.</summary>
public sealed class RefreshTokenTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Refresh_returns_a_new_pair_that_works()
    {
        // Arrange
        var login = await LoginAsync(TestUsers.SaljMember);

        // Act: byt in refresh token mot ett nytt par
        var response = await RefreshAsync(login.RefreshToken);

        // Assert: 200, en ny refresh token (roterad), och den nya access token fungerar
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var pair = (await response.Content.ReadFromJsonAsync<TokenPair>())!;
        Assert.NotEqual(login.RefreshToken, pair.RefreshToken);
        Assert.Equal(HttpStatusCode.OK, (await GetMeAsync(pair.AccessToken)).StatusCode);
    }

    // Test 2: en redan använd refresh token nekas, och då återkallas hela kedjan
    [Fact]
    public async Task Refresh_with_used_refresh_token_is_rejected_and_revokes_the_entire_chain()
    {
        // Arrange: logga in (R1) och rotera en gång (R2), precis som en vanlig användare
        var login = await LoginAsync(TestUsers.SaljMember);
        var firstRefresh = await RefreshAsync(login.RefreshToken);
        Assert.Equal(HttpStatusCode.OK, firstRefresh.StatusCode);
        var pair = (await firstRefresh.Content.ReadFromJsonAsync<TokenPair>())!;

        // Act: någon använder den redan använda R1 igen, alltså en stulen kopia
        var reuse = await RefreshAsync(login.RefreshToken);

        // Assert: R1 nekas, och även R2 är nu återkallad, så både tjuven och användaren måste logga in igen
        Assert.Equal(HttpStatusCode.Unauthorized, reuse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(pair.RefreshToken)).StatusCode);
    }

    // Test 3: en utgången refresh token nekas
    [Fact]
    public async Task Refresh_token_works_for_6_days_but_is_rejected_after_8()
    {
        // Arrange
        var login = await LoginAsync(TestUsers.SaljMember);

        // Act och Assert: efter 6 dagar går det fortfarande att förnya
        factory.Clock.Advance(TimeSpan.FromDays(6));
        var afterSixDays = await RefreshAsync(login.RefreshToken);
        Assert.Equal(HttpStatusCode.OK, afterSixDays.StatusCode);
        var pair = (await afterSixDays.Content.ReadFromJsonAsync<TokenPair>())!;

        // ...men 2 dagar till, alltså 8 dagar efter inloggningen, är kedjan för gammal
        factory.Clock.Advance(TimeSpan.FromDays(2));
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(pair.RefreshToken)).StatusCode);
    }

    // Test 4: efter logout slutar refresh token att fungera
    [Fact]
    public async Task Refresh_token_is_revoked_after_logout()
    {
        // Arrange: logga in och rotera en gång, precis som en vanlig användare
        var login = await LoginAsync(TestUsers.SaljMember);
        var firstRefresh = await RefreshAsync(login.RefreshToken);
        Assert.Equal(HttpStatusCode.OK, firstRefresh.StatusCode);
        var pair = (await firstRefresh.Content.ReadFromJsonAsync<TokenPair>())!;

        // Act: logga ut
        var logout = await _client.PostAsJsonAsync("/api/auth/logout", new { refreshToken = pair.RefreshToken });
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);

        // Assert: refresh token är nu återkallad, och det går inte att förnya
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(pair.RefreshToken)).StatusCode);
    }

    private async Task<TokenPair> LoginAsync(string email)
    {
        var response = await _client.PostAsJsonAsync("/api/auth/login", new { email, password = TestUsers.Password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<TokenPair>())!;
    }

    private Task<HttpResponseMessage> RefreshAsync(string refreshToken) =>
        _client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken });

    private async Task<HttpResponseMessage> GetMeAsync(string accessToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return await _client.SendAsync(request);
    }

    /// <summary>The JSON the client sees from login and refresh.</summary>
    private sealed record TokenPair(string AccessToken, DateTimeOffset ExpiresAt, string RefreshToken);
}
