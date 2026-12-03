namespace NileSpice.Application.Abstractions.Identity;

/// <summary>What the sign-in cookie remembers about a person, on top of what Identity adds.</summary>
public static class AccountClaimTypes
{
    public const string FullName = "urn:nilespice:full-name";
    public const string Photo = "urn:nilespice:photo-link";
}
