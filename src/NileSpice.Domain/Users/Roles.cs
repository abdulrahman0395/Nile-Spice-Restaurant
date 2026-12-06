namespace NileSpice.Domain.Users;

/// <summary>Everyone has one. What each staff role may do is in <see cref="Access"/>.</summary>
public static class Roles
{
    public const string Owner = "Owner";
    public const string Manager = "Manager";
    public const string Host = "Host";
    public const string Chef = "Chef";
    public const string Waiter = "Waiter";
    public const string Customer = "Customer";

    /// <summary>Highest first.</summary>
    public static readonly IReadOnlyList<string> Staff = [Owner, Manager, Host, Chef, Waiter];

    public static readonly IReadOnlyList<string> All = [.. Staff, Customer];

    /// <summary>The staff a manager can add, move between these roles, and remove.</summary>
    public static readonly IReadOnlyList<string> Crew = [Host, Chef, Waiter];
}
