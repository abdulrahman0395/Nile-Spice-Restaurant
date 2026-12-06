using NileSpice.Domain.Users;

namespace NileSpice.Application.Abstractions.Identity;

public interface ICurrentUser
{
    Guid? Id { get; }

    string? FullName { get; }

    string? Photo { get; }

    bool IsInRole(string role);

    /// <summary>Null when signed out.</summary>
    string? Role => Roles.All.FirstOrDefault(IsInRole);

    bool Can(Permission permission) => Access.RolesWith(permission).Any(IsInRole);
}
