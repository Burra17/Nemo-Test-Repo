namespace Starter.Api.Features.Auth;

/// <summary>
/// Named authorization rules. Each rule lives in one place (Program.cs), and the endpoints only say which rule
/// they need, instead of role names spread all over the code.
/// </summary>
public static class Policies
{
    /// <summary>Only a TeamLead may delete todos (in their own team; the team filter is in the repository).</summary>
    public const string CanDeleteTodos = "CanDeleteTodos";
}
