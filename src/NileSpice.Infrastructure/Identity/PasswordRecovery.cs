using Microsoft.AspNetCore.Identity;
using NileSpice.Application.Abstractions.Identity;
using NileSpice.Application.Accounts;
using NileSpice.Domain.Common;
using NileSpice.Infrastructure.Persistence;

namespace NileSpice.Infrastructure.Identity;

internal sealed class PasswordRecovery(UserManager<ApplicationUser> users, AppDbContext db) : IPasswordRecovery
{
    public async Task<(UserDto User, string Token)?> CreateTokenAsync(string email, CancellationToken cancellationToken)
    {
        var user = await users.FindByNameAsync(email.Trim());
        return user is null ? null : (user.ToDto(), await users.GeneratePasswordResetTokenAsync(user));
    }

    public async Task<Result> ResetAsync(string email, string token, string newPassword, CancellationToken cancellationToken)
    {
        var user = await users.FindByNameAsync(email.Trim());
        if (user is null) return Result.Failure(AccountErrors.ResetLinkInvalid);

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var result = await users.ResetPasswordAsync(user, token, newPassword);

        // Opening the emailed link proves who owns the address. Until then anyone could have made this account
        // and connected their own Google to it, so those connections go.
        if (result.Succeeded && !user.EmailConfirmed)
        {
            foreach (var login in await users.GetLoginsAsync(user))
            {
                result = await users.RemoveLoginAsync(user, login.LoginProvider, login.ProviderKey);
                if (!result.Succeeded) return result.ToResult();
            }

            user.EmailConfirmed = true;
        }

        // A new password ends a lock after wrong tries. It doesn't end one an admin put there.
        if (result.Succeeded && !user.IsBlocked) result = await users.SetLockoutEndDateAsync(user, null);
        if (result.Succeeded) await transaction.CommitAsync(cancellationToken);
        return result.ToResult();
    }
}
