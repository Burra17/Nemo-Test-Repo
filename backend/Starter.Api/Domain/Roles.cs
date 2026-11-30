namespace Starter.Api.Domain;

/// <summary>The two roles in the app. Everyone who registers becomes a <see cref="Member"/>.</summary>
public static class Roles
{
    public const string Member = "Member";
    public const string TeamLead = "TeamLead";

    public static readonly string[] All = [Member, TeamLead];
}
