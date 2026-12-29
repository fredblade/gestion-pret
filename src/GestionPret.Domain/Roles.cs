namespace GestionPret.Domain;

public static class Roles
{
    public const string Applicant = "applicant";
    public const string Analyst = "analyst";
    public const string Manager = "manager";
    public const string Admin = "admin";

    public static readonly IReadOnlyList<string> All = [Applicant, Analyst, Manager, Admin];
}

/// <summary>Who performs an action. Built from the access token, never from the request body.</summary>
public sealed record Actor(Guid Id, string Name, IReadOnlyCollection<string> Roles)
{
    public bool Is(string role) => Roles.Contains(role);
}
