using NileSpice.Domain.Common;

namespace NileSpice.Application.Abstractions.Identity;

/// <summary>Adapter over the Identity library, so the rest of the app never touches it directly.</summary>
public interface IUserAccounts
{
    Task<UserDto?> FindAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Null when there is no such account.</summary>
    Task<string?> FindRoleAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<UserDto>> ListInRoleAsync(string role, CancellationToken cancellationToken);

    Task<int> CountInRoleAsync(string role, CancellationToken cancellationToken);

    /// <summary>Creates the account. Without a password, the person signs in through Google only.</summary>
    Task<Result<Guid>> CreateAsync(NewUser user, string? password, CancellationToken cancellationToken);

    Task<Result> UpdateAsync(Guid id, UserChanges changes, CancellationToken cancellationToken);

    Task<Result> SetPhotoAsync(Guid id, string? photo, CancellationToken cancellationToken);

    Task<Result> SetPhoneAsync(Guid id, string? phone, CancellationToken cancellationToken);

    /// <summary>The person's role now. Null when the account is locked or gone.</summary>
    Task<string?> FindActiveRoleAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Replaces every role the person had, and ends their sessions.</summary>
    Task<Result> SetRoleAsync(Guid id, string role, CancellationToken cancellationToken);

    /// <summary>Locks the account until someone opens it again, and ends its sessions. Or opens it.</summary>
    Task<Result> SetLockedAsync(Guid id, bool locked, CancellationToken cancellationToken);

    Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Changes the password, or sets the first one when the account has none.</summary>
    Task<Result> ChangePasswordAsync(Guid id, string? currentPassword, string newPassword, CancellationToken cancellationToken);

    Task<bool> CheckPasswordAsync(Guid id, string? password, CancellationToken cancellationToken);

    /// <summary>Replaces the password without knowing the old one. For staff who look after accounts.</summary>
    Task<Result> ReplacePasswordAsync(Guid id, string newPassword, CancellationToken cancellationToken);
}

public interface ISignInService
{
    /// <summary>Signs in with an email or a mobile number, and the password.</summary>
    Task<SignInOutcome> SignInAsync(string login, string password, bool remember, CancellationToken cancellationToken);

    Task SignInAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>
    /// Asks the database whether this session still counts. A new password, a new role, a lock or a delete ends it.
    /// </summary>
    Task<bool> IsSessionGoodAsync(CancellationToken cancellationToken);

    /// <summary>Renews the cookie after the account changed, so the person stays signed in.</summary>
    Task RefreshAsync(Guid userId, CancellationToken cancellationToken);

    Task SignOutAsync(CancellationToken cancellationToken);
}

public interface IPasswordRecovery
{
    /// <summary>Null when no account uses this email.</summary>
    Task<(UserDto User, string Token)?> CreateTokenAsync(string email, CancellationToken cancellationToken);

    Task<Result> ResetAsync(string email, string token, string newPassword, CancellationToken cancellationToken);
}

public interface IExternalLogins
{
    IReadOnlyList<ExternalProvider> Providers { get; }

    /// <summary>The person waiting to finish signing in, or null.</summary>
    Task<ExternalProfile?> GetPendingAsync(CancellationToken cancellationToken);

    Task<ExternalSignIn> SignInAsync(CancellationToken cancellationToken);

    /// <summary>Creates an account and attaches the pending login to it, as one step.</summary>
    Task<Result<Guid>> CreateAccountAsync(NewUser user, CancellationToken cancellationToken);

    /// <summary>Attaches the pending login to an account the person is already signed in to.</summary>
    Task<Result<string>> ConnectAsync(Guid userId, CancellationToken cancellationToken);

    Task<Result> DisconnectAsync(Guid userId, string provider, CancellationToken cancellationToken);

    Task<IReadOnlyList<string>> ListConnectedAsync(Guid userId, CancellationToken cancellationToken);
}
