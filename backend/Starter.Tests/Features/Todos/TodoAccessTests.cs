using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Starter.Api.Data;
using Starter.Api.Features.Todos;

namespace Starter.Tests.Features.Todos;

/// <summary>Övning 10: testmatrisen. Rätt person kommer in, och fel person kommer INTE in.</summary>
public sealed class TodoAccessTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    // Prioriteten kommer som text ("High"), så JSON-läsaren behöver samma inställning som API:t
    private static readonly JsonSerializerOptions Json =
        new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    // Rad 1
    [Fact]
    public async Task Request_without_token_returns_401()
    {
        var response = await factory.CreateClient().GetAsync("/api/todos");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // Rad 2: Sälj Member listar → 200, och bara Säljs uppgifter
    [Fact]
    public async Task Salj_member_sees_only_salj_todos()
    {
        var client = await factory.LoggedInAs(TestUsers.SaljMember);

        var response = await client.GetAsync("/api/todos");

        // Assert: statuskoden först, sedan innehållet
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var titles = (await response.Content.ReadFromJsonAsync<List<TodoResponse>>(Json))!.Select(t => t.Title).ToList();
        Assert.Contains("Ring tillbaka till Volvo om offerten", titles);
        Assert.DoesNotContain(titles, t => t.Contains("Lönekörning"));
    }

    // Rad 3
    [Fact]
    public async Task Get_other_teams_todo_returns_404()
    {
        var client = await factory.LoggedInAs(TestUsers.SaljMember);

        var response = await client.GetAsync($"/api/todos/{TeamSeed.EkonomiPayrollId}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // Rad 4: Sälj Member raderar en Sälj-uppgift → 403
    [Fact]
    public async Task Salj_member_cannot_delete_own_teams_todo()
    {
        // Arrange: Anna skapar en egen uppgift, så vi inte rör de seedade
        var client = await factory.LoggedInAs(TestUsers.SaljMember);
        var created = await client.PostAsJsonAsync("/api/todos", new { title = "Uppgift som Anna inte får radera" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var todo = (await created.Content.ReadFromJsonAsync<TodoResponse>(Json))!;

        // Act: Anna (Member) försöker radera den
        var response = await client.DeleteAsync($"/api/todos/{todo.Id}");

        // Assert: 403, och uppgiften finns kvar
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var afterwards = await client.GetAsync($"/api/todos/{todo.Id}");
        Assert.Equal(HttpStatusCode.OK, afterwards.StatusCode);
    }

    // Rad 5: Sälj TeamLead raderar en Sälj-uppgift → 204
    [Fact]
    public async Task Salj_teamlead_can_delete_salj_todo()
    {
        // Arrange: Sälj-leaden skapar en egen uppgift, så vi inte rör de seedade
        var client = await factory.LoggedInAs(TestUsers.SaljLead);
        var created = await client.PostAsJsonAsync("/api/todos", new { title = "Uppgift som leaden får radera" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var todo = (await created.Content.ReadFromJsonAsync<TodoResponse>(Json))!;

        // Act: Sälj-leaden (TeamLead) raderar den
        var response = await client.DeleteAsync($"/api/todos/{todo.Id}");

        // Assert: 204, och uppgiften är borta
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var afterwards = await client.GetAsync($"/api/todos/{todo.Id}");
        Assert.Equal(HttpStatusCode.NotFound, afterwards.StatusCode);
    }

    // Rad 6: Sälj TeamLead raderar Ekonomis uppgift → 404
    [Fact]
    public async Task Salj_teamlead_cannot_delete_ekonomi_todo()
    {
        var client = await factory.LoggedInAs(TestUsers.SaljLead);

        var response = await client.DeleteAsync($"/api/todos/{TeamSeed.EkonomiPayrollId}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        // logga in som Ekonomi-lead och kontrollera att uppgiften finns kvar
        var ekonomiClient = await factory.LoggedInAs(TestUsers.EkonomiLead);
        var afterwards = await ekonomiClient.GetAsync($"/api/todos/{TeamSeed.EkonomiPayrollId}");
        Assert.Equal(HttpStatusCode.OK, afterwards.StatusCode);
    }
}
