using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NileSpice.Application.Abstractions.Identity;
using NileSpice.Application.Accounts;
using NileSpice.Domain.Common;
using NileSpice.Infrastructure.Persistence;

namespace NileSpice.Infrastructure.Identity;

internal sealed class UserAccounts(UserManager<ApplicationUser> users, AppDbContext db) : IUserAccounts
{
    public async Task<UserDto?> FindAsync(int id, CancellationToken cancellationToken) => (await GetAsync(id))?.ToDto();

    public async Task<UserDto?> FindInRoleAsync(int id, string role, CancellationToken cancellationToken)
    {
        var user = await GetAsync(id);
        return user is not null && await users.IsInRoleAsync(user, role) ? user.ToDto() : null;
    }

    public async Task<IReadOnlyList<UserDto>> ListInRoleAsync(string role, CancellationToken cancellationToken)
    {
        var people = await users.GetUsersInRoleAsync(role);
        return [.. people.OrderBy(u => u.Id).Select(u => u.ToDto())];
    }

    public Task<int> CountInRoleAsync(string role, CancellationToken cancellationToken) =>
        (from link in db.UserRoles
         join found in db.Roles on link.RoleId equals found.Id
         where found.Name == role
         select link).CountAsync(cancellationToken);

    public async Task<Result<int>> CreateAsync(NewUser user, string? password, CancellationToken cancellationToken)
    {
        var created = user.ToUser();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var result = password is null ? await users.CreateAsync(created) : await users.CreateAsync(created, password);
            if (result.Succeeded) result = await users.AddToRoleAsync(created, user.Role);
            if (!result.Succeeded) return Result<int>.Failure(result.ToErrors());
        }
        catch (DbUpdateException)
        {
            // Two people took the same email in the same moment; the database kept the first.
            return AccountErrors.EmailTaken;
        }

        await transaction.CommitAsync(cancellationToken);
        return created.Id;
    }

    public async Task<Result> UpdateAsync(int id, UserChanges changes, CancellationToken cancellationToken)
    {
        var user = await GetAsync(id);
        if (user is null) return Result.Failure(AccountErrors.NotFound);

        user.FullName = changes.FullName.Trim();
        var email = changes.Email.Trim();
        if (!string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase)) user.EmailConfirmed = false;
        user.Email = user.UserName = email;
        user.BirthDate = changes.BirthDate;
        user.Photo = changes.Photo.ToNullIfEmpty();
        SetPhone(user, changes.Phone);
        return (await users.UpdateAsync(user)).ToResult();
    }

    public async Task<Result> SetPhotoAsync(int id, string? photo, CancellationToken cancellationToken)
    {
        var user = await GetAsync(id);
        if (user is null) return Result.Failure(AccountErrors.NotFound);

        user.Photo = photo.ToNullIfEmpty();
        return (await users.UpdateAsync(user)).ToResult();
    }

    public async Task<Result> SetPhoneAsync(int id, string? phone, CancellationToken cancellationToken)
    {
        var user = await GetAsync(id);
        if (user is null) return Result.Failure(AccountErrors.NotFound);

        SetPhone(user, phone);
        return (await users.UpdateAsync(user)).ToResult();
    }

    public async Task<bool> IsActiveInRoleAsync(int id, string role, CancellationToken cancellationToken)
    {
        var user = await GetAsync(id);
        return user is { IsBlocked: false } && await users.IsInRoleAsync(user, role);
    }

    public async Task<Result> SetRoleAsync(int id, string role, CancellationToken cancellationToken)
    {
        var user = await GetAsync(id);
        if (user is null) return Result.Failure(AccountErrors.NotFound);

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var result = await users.RemoveFromRolesAsync(user, await users.GetRolesAsync(user));
        if (result.Succeeded) result = await users.AddToRoleAsync(user, role);
        if (result.Succeeded) result = await users.UpdateSecurityStampAsync(user);
        if (result.Succeeded) await transaction.CommitAsync(cancellationToken);
        return result.ToResult();
    }

    public async Task<Result> SetLockedAsync(int id, bool locked, CancellationToken cancellationToken)
    {
        var user = await GetAsync(id);
        if (user is null) return Result.Failure(AccountErrors.NotFound);

        var result = await users.SetLockoutEnabledAsync(user, true);
        if (result.Succeeded) result = await users.SetLockoutEndDateAsync(user, locked ? DateTimeOffset.MaxValue : null);
        if (result.Succeeded) result = await users.ResetAccessFailedCountAsync(user);
        if (result.Succeeded && locked) result = await users.UpdateSecurityStampAsync(user);
        return result.ToResult();
    }

    public async Task<Result> DeleteAsync(int id, CancellationToken cancellationToken)
    {
        var user = await GetAsync(id);
        return user is null ? Result.Failure(AccountErrors.NotFound) : (await users.DeleteAsync(user)).ToResult();
    }

    public async Task<Result> ChangePasswordAsync(int id, string? currentPassword, string newPassword, CancellationToken cancellationToken)
    {
        var user = await GetAsync(id);
        if (user is null) return Result.Failure(AccountErrors.NotFound);

        var result = user.PasswordHash is null
            ? await users.AddPasswordAsync(user, newPassword)
            : await users.ChangePasswordAsync(user, currentPassword ?? "", newPassword);
        return result.ToResult();
    }

    public async Task<bool> CheckPasswordAsync(int id, string? password, CancellationToken cancellationToken) =>
        await GetAsync(id) is { } user && await users.CheckPasswordAsync(user, password ?? "");

    public async Task<Result> ReplacePasswordAsync(int id, string newPassword, CancellationToken cancellationToken)
    {
        var user = await GetAsync(id);
        if (user is null) return Result.Failure(AccountErrors.NotFound);

        var token = await users.GeneratePasswordResetTokenAsync(user);
        var result = await users.ResetPasswordAsync(user, token, newPassword);
        if (result.Succeeded && !user.IsBlocked) result = await users.SetLockoutEndDateAsync(user, null);
        return result.ToResult();
    }

    private static void SetPhone(ApplicationUser user, string? phone)
    {
        if (user.PhoneNumber != phone) user.PhoneNumberConfirmed = false;
        user.PhoneNumber = phone;
    }

    private Task<ApplicationUser?> GetAsync(int id) => users.FindByIdAsync(id.ToString());
}
