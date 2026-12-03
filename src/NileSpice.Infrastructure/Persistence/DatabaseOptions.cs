namespace NileSpice.Infrastructure.Persistence;

public sealed class DatabaseOptions
{
    /// <summary>Update the database when the app starts. Handy on a developer's PC.</summary>
    public bool MigrateOnStartup { get; set; }

    /// <summary>Fill empty tables with sample dishes, employees and one customer.</summary>
    public bool SeedDemoData { get; set; }
}

/// <summary>The first admin. Created once, when no admin exists and both email and password are set.</summary>
public sealed class FirstAdminOptions
{
    public string FullName { get; set; } = "Admin";

    public string? Email { get; set; }

    public string? Password { get; set; }
}
