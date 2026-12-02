using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Starter.Api.Features.Todos;

namespace Starter.Tests.Features.Todos;

public sealed class TeamIsolationTests(ApiFactory factory) :
    IClassFixture<ApiFactory>
{

    // Samma JSON-inställningar som i TodosApiTests: prioriteten skickas som text ("High"), inte som ett tal.
    private static readonly JsonSerializerOptions Json =
        new(JsonSerializerDefaults.Web)
        {
            Converters = { new JsonStringEnumConverter() }
        };

    // Logs in for real as the team's TeamLead. The team comes from the token, never from a header.
    private Task<HttpClient> ClientFor(string team) => factory.LoggedInAs(TestUsers.LeadOf(team));

    private async Task<TodoResponse> CreateAsEkonomi(string title)
    {
        var created = await (await ClientFor("ekonomi")).PostAsJsonAsync("/api/todos", new { title });
        return (await created.Content.ReadFromJsonAsync<TodoResponse>(Json))!;
    }

    [Fact]
    [Trait("Abuse", "MB-1.1")]
    public async Task Another_teams_todo_returns_404_and_no_data()
    {
        // Arrange: ekonomi skapar en egen uppgift
        var created = await (await ClientFor("ekonomi")).PostAsJsonAsync("/api/todos", new { title = "Hemlig lönekörning" });
        var todo = await created.Content.ReadFromJsonAsync<TodoResponse>(Json);

        // Act: sälj försöker hämta den med dess id
        var response = await (await ClientFor("salj")).GetAsync($"/api/todos/{todo!.Id}");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.DoesNotContain("Hemlig lönekörning", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    [Trait("Abuse", "MB-2.1")]
    public async Task Marking_another_teams_todo_done_returns_404()
    {
        // Arrange
        var todo = await CreateAsEkonomi("Betala leverantörer");

        // Act: sälj försöker bocka av ekonomis uppgift
        var response = await (await ClientFor("salj")).PutAsync($"/api/todos/{todo.Id}/done", null);

        // Assert: 404, och uppgiften är fortfarande inte klar när ekonomi tittar
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var afterwards = await (await ClientFor("ekonomi")).GetFromJsonAsync<TodoResponse>($"/api/todos/{todo.Id}", Json);
        Assert.False(afterwards!.IsDone);
    }

    [Fact]
    [Trait("Abuse", "MB-2.2")]
    public async Task Updating_another_teams_todo_returns_404()
    {
        // Arrange
        var todo = await CreateAsEkonomi("Bokslut december");

        // Act: sälj försöker ändra titeln på ekonomis uppgift
        var response = await (await ClientFor("salj")).PutAsJsonAsync(
            $"/api/todos/{todo.Id}", new { title = "Hackad av salj", priority = "Normal" });

        // Assert: 404, och titeln är oförändrad när ekonomi tittar
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var afterwards = await (await ClientFor("ekonomi")).GetFromJsonAsync<TodoResponse>($"/api/todos/{todo.Id}", Json);
        Assert.Equal("Bokslut december", afterwards!.Title);
    }

    [Fact]
    [Trait("Abuse", "MB-2.2")]
    public async Task Deleting_another_teams_todo_returns_404()
    {
        // Arrange
        var todo = await CreateAsEkonomi("Lönekörning januari");

        // Act: sälj försöker ta bort ekonomis uppgift
        var response = await (await ClientFor("salj")).DeleteAsync($"/api/todos/{todo.Id}");

        // Assert: 404, och ekonomi kan fortfarande hämta sin uppgift
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var afterwards = await (await ClientFor("ekonomi")).GetAsync($"/api/todos/{todo.Id}");
        Assert.Equal(HttpStatusCode.OK, afterwards.StatusCode);
    }
}
