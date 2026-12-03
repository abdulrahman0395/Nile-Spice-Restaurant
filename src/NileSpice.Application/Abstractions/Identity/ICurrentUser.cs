namespace NileSpice.Application.Abstractions.Identity;

public interface ICurrentUser
{
    int? Id { get; }

    string? FullName { get; }

    string? Photo { get; }

    bool IsInRole(string role);
}
