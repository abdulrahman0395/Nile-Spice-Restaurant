namespace NileSpice.Application.Abstractions.Identity;

public sealed record UserDto(Guid Id, string FullName, string Email, DateOnly? BirthDate, string? Photo, string? Phone, bool HasPassword);

public sealed record NewUser(string FullName, string Email, DateOnly? BirthDate, string? Photo, string Role, string? Phone = null);

public sealed record UserChanges(string FullName, string Email, DateOnly? BirthDate, string? Photo, string? Phone);

/// <summary>
/// What Google told us about the person who just came back from their sign-in page.
/// <see cref="Email"/> is null unless Google confirmed that it belongs to them.
/// </summary>
public sealed record ExternalProfile(string Provider, string? FullName, string? Email, string? Photo);

/// <summary>A sign-in provider the app knows about. <see cref="IsReady"/> is false until its keys are in the settings.</summary>
public sealed record ExternalProvider(string Name, bool IsReady);

public enum SignInOutcome
{
    SignedIn,

    /// <summary>Too many wrong tries.</summary>
    LockedOut,

    /// <summary>An admin locked the account.</summary>
    Blocked,
    WrongDetails
}

/// <summary><see cref="UserId"/> is null when the person has no account here yet.</summary>
public sealed record ExternalSignIn(ExternalSignInOutcome Outcome, string? Provider = null, Guid? UserId = null);

public enum ExternalSignInOutcome
{
    SignedIn,
    LockedOut,
    Blocked,
    NeedsAccount,
    NoExternalLogin
}
