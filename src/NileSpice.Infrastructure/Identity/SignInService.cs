using Microsoft.AspNetCore.Identity;
using NileSpice.Application.Abstractions.Identity;

namespace NileSpice.Infrastructure.Identity;

internal sealed class SignInService(SignInManager<ApplicationUser> signIn, UserManager<ApplicationUser> users) : ISignInService
{
    public async Task<SignInOutcome> SignInAsync(string email, string password, bool remember, CancellationToken cancellationToken)
    {
        var user = await users.FindByNameAsync(email.Trim());
        if (user is null) return SignInOutcome.WrongDetails;

        var result = await signIn.PasswordSignInAsync(user, password, remember, lockoutOnFailure: true);
        if (result.Succeeded) return SignInOutcome.SignedIn;
        if (result.IsLockedOut) return user.IsBlocked ? SignInOutcome.Blocked : SignInOutcome.LockedOut;
        return SignInOutcome.WrongDetails;
    }

    public async Task SignInAsync(int userId, CancellationToken cancellationToken)
    {
        if (await users.FindByIdAsync(userId.ToString()) is { } user) await signIn.SignInAsync(user, isPersistent: false);
    }

    public async Task<bool> IsSessionGoodAsync(CancellationToken cancellationToken) =>
        await signIn.ValidateSecurityStampAsync(signIn.Context.User) is not null;

    public async Task RefreshAsync(int userId, CancellationToken cancellationToken)
    {
        if (await users.FindByIdAsync(userId.ToString()) is not { } user) return;

        // A new cookie would outlive the lock.
        if (user.IsBlocked) await signIn.SignOutAsync();
        else await signIn.RefreshSignInAsync(user);
    }

    public Task SignOutAsync(CancellationToken cancellationToken) => signIn.SignOutAsync();
}
