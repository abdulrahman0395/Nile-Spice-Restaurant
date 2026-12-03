using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NileSpice.Application.Abstractions.Identity;
using NileSpice.Application.Accounts;
using NileSpice.Domain.Common;
using NileSpice.Infrastructure.Persistence;

namespace NileSpice.Infrastructure.Identity;

internal sealed class ExternalLogins(
    SignInManager<ApplicationUser> signIn,
    UserManager<ApplicationUser> users,
    AppDbContext db,
    IHttpContextAccessor http,
    IOptions<AuthenticationOptions> authentication) : IExternalLogins
{
    public IReadOnlyList<ExternalProvider> Providers { get; } =
        [.. ExternalProviders.Names.Select(name => new ExternalProvider(name, authentication.Value.SchemeMap.ContainsKey(name)))];

    public async Task<ExternalProfile?> GetPendingAsync(CancellationToken cancellationToken)
    {
        var info = await signIn.GetExternalLoginInfoAsync();
        if (info is null) return null;

        var confirmed = bool.TryParse(info.Principal.FindFirstValue(ExternalProviders.EmailConfirmedClaim), out var value) && value;
        return new ExternalProfile(
            info.LoginProvider,
            info.Principal.FindFirstValue(ClaimTypes.Name),
            confirmed ? info.Principal.FindFirstValue(ClaimTypes.Email) : null,
            info.Principal.FindFirstValue(ExternalProviders.PhotoClaim));
    }

    public async Task<ExternalSignIn> SignInAsync(CancellationToken cancellationToken)
    {
        var info = await signIn.GetExternalLoginInfoAsync();
        if (info is null) return new ExternalSignIn(ExternalSignInOutcome.NoExternalLogin);

        var result = await signIn.ExternalLoginSignInAsync(info.LoginProvider, info.ProviderKey, isPersistent: false, bypassTwoFactor: true);
        var user = await users.FindByLoginAsync(info.LoginProvider, info.ProviderKey);
        var outcome = result.Succeeded ? ExternalSignInOutcome.SignedIn
            : result.IsLockedOut && user is { IsBlocked: true } ? ExternalSignInOutcome.Blocked
            : result.IsLockedOut ? ExternalSignInOutcome.LockedOut
            : ExternalSignInOutcome.NeedsAccount;
        return new ExternalSignIn(outcome, info.LoginProvider, user?.Id);
    }

    public async Task<Result<int>> CreateAccountAsync(NewUser user, CancellationToken cancellationToken)
    {
        var info = await signIn.GetExternalLoginInfoAsync();
        if (info is null) return AccountErrors.ExternalFailed;

        var created = user.ToUser();
        created.EmailConfirmed = true;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var result = await users.CreateAsync(created);
            if (result.Succeeded) result = await users.AddToRoleAsync(created, user.Role);
            if (result.Succeeded) result = await users.AddLoginAsync(created, info);
            if (!result.Succeeded)
            {
                return Result<int>.Failure([.. result.ToErrors().Select(e => e == AccountErrors.EmailTaken ? AccountErrors.ExternalEmailTaken : e)]);
            }
        }
        catch (DbUpdateException)
        {
            return AccountErrors.ExternalEmailTaken;
        }

        await transaction.CommitAsync(cancellationToken);
        await ForgetPendingAsync();
        return created.Id;
    }

    public async Task<Result<string>> ConnectAsync(int userId, CancellationToken cancellationToken)
    {
        // Passing the id makes Identity check that the same person started and finished this.
        var info = await signIn.GetExternalLoginInfoAsync(userId.ToString());

        // Checks that this session is still good. A password reset ends old sessions, and one of them
        // must not be able to add a new way in during the minute it takes the site to notice.
        var user = await signIn.ValidateSecurityStampAsync(http.HttpContext!.User);
        if (info is null || user is null || user.Id != userId) return AccountErrors.ExternalFailed;

        var result = await users.AddLoginAsync(user, info);
        await ForgetPendingAsync();
        return result.Succeeded ? info.LoginProvider : Result<string>.Failure(result.ToErrors());
    }

    public async Task<Result> DisconnectAsync(int userId, string provider, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null) return Result.Failure(AccountErrors.NotFound);

        foreach (var login in (await users.GetLoginsAsync(user)).Where(l => l.LoginProvider == provider))
        {
            var removed = await users.RemoveLoginAsync(user, login.LoginProvider, login.ProviderKey);
            if (!removed.Succeeded) return removed.ToResult();
        }

        return Result.Success();
    }

    public async Task<IReadOnlyList<string>> ListConnectedAsync(int userId, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        return user is null ? [] : [.. (await users.GetLoginsAsync(user)).Select(l => l.LoginProvider)];
    }

    private Task ForgetPendingAsync() => http.HttpContext!.SignOutAsync(IdentityConstants.ExternalScheme);
}
