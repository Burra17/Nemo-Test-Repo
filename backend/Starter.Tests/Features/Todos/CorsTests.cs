namespace Starter.Tests.Features.Todos;

public sealed class CorsTests(TodosApiTests.ApiFactory factory) : IClassFixture<TodosApiTests.ApiFactory>
{
    private async Task<HttpResponseMessage> GetFrom(string origin)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/todos");
        request.Headers.Add("Origin", origin);
        return await factory.CreateClient().SendAsync(request);
    }

    [Fact]
    [Trait("Abuse", "MB-6.1")]
    public async Task Another_website_is_not_allowed_to_read_the_response()
    {
        // Act: webbläsaren på en ond sida anropar API:t
        var response = await GetFrom("https://evil.example");

        // Assert: svaret säger inget om att den sidan får läsa det
        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    [Trait("Abuse", "MB-6.2")]
    public async Task Our_own_frontend_is_allowed_to_read_the_response()
    {
        // Act: vår egen frontend anropar API:t
        var response = await GetFrom("http://localhost:5173");

        // Assert: svaret tillåter just vår frontend, inte alla
        Assert.Equal("http://localhost:5173", response.Headers.GetValues("Access-Control-Allow-Origin").Single());
    }

    [Fact]
    public async Task Our_own_frontend_may_send_the_token_in_the_Authorization_header()
    {
        // Arrange: innan webbläsaren skickar en token frågar den API:t om lov (en preflight)
        var request = new HttpRequestMessage(HttpMethod.Options, "/api/auth/me");
        request.Headers.Add("Origin", "http://localhost:5173");
        request.Headers.Add("Access-Control-Request-Method", "GET");
        request.Headers.Add("Access-Control-Request-Headers", "authorization");

        // Act
        var response = await factory.CreateClient().SendAsync(request);

        // Assert: Authorization finns bland de headers vår frontend får skicka
        Assert.True(response.Headers.TryGetValues("Access-Control-Allow-Headers", out var allowed));
        Assert.Contains("authorization", string.Join(",", allowed).ToLowerInvariant());
    }
}
