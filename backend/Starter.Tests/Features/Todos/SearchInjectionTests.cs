using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Starter.Api.Features.Todos;

namespace Starter.Tests.Features.Todos;

public sealed class SearchInjectionTests(ApiFactory factory) :
    IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions Json =
        new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    // Logs in for real as the team's TeamLead. The team comes from the token, never from a header.
    private Task<HttpClient> ClientFor(string team) => factory.LoggedInAs(TestUsers.LeadOf(team));

    private static string SearchUrl(string query) => $"/api/todos/search?q={Uri.EscapeDataString(query)}";

    [Fact]
    [Trait("Abuse", "MB-4.1")]
    public async Task Search_with_sql_returns_no_todos_from_other_teams()
    {
        // Arrange: ekonomi har en uppgift som sälj inte får se
        await (await ClientFor("ekonomi")).PostAsJsonAsync("/api/todos", new { title = "Hemlig lönekörning" });

        // Act: sälj söker med SQL i sökfältet
        var response = await (await ClientFor("salj")).GetAsync(SearchUrl("' OR 1=1 --"));

        // Assert: 200, och inga uppgifter alls, eftersom ingen titel innehåller den texten
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var todos = await response.Content.ReadFromJsonAsync<List<TodoResponse>>(Json);
        Assert.Empty(todos!);
    }

    [Fact]
    [Trait("Abuse", "MB-4.2")]
    public async Task Search_with_a_single_quote_returns_200_and_no_database_error()
    {
        // Act: sälj söker på ett ensamt citattecken
        var response = await (await ClientFor("salj")).GetAsync(SearchUrl("'"));

        // Assert: 200, och svaret avslöjar ingenting om databasen
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain("SQLite", await response.Content.ReadAsStringAsync());
    }
}
