using Microsoft.AspNetCore.Identity;

namespace NileSpice.Infrastructure.Identity;

public sealed class ApplicationUser : IdentityUser<Guid>
{
    public required string FullName { get; set; }

    public DateOnly? BirthDate { get; set; }

    public string? Photo { get; set; }

    /// <summary>Set by the database. Null for accounts made before this was recorded.</summary>
    public DateTimeOffset? CreatedAt { get; private set; }

    /// <summary>Null until the first sign-in that was recorded.</summary>
    public DateTimeOffset? LastSignInAt { get; private set; }

    /// <summary>An admin locked the account. A lock after wrong tries ends by itself instead.</summary>
    public bool IsBlocked => LockoutEnd == DateTimeOffset.MaxValue;
}
