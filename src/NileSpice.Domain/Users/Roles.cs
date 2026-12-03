namespace NileSpice.Domain.Users;

public static class Roles
{
    public const string Admin = "Admin";
    public const string Employee = "Employee";
    public const string Customer = "Customer";

    public static readonly IReadOnlyList<string> All = [Admin, Employee, Customer];
}
