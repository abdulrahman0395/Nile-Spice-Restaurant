using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace NileSpice.Infrastructure.Identity;

/// <summary>People sign in with their mobile number too, so no two accounts can share one.</summary>
internal sealed class UniquePhoneValidator : IUserValidator<ApplicationUser>
{
    public const string Code = "DuplicatePhoneNumber";

    public async Task<IdentityResult> ValidateAsync(UserManager<ApplicationUser> manager, ApplicationUser user) =>
        user.PhoneNumber is { } phone && await manager.Users.AnyAsync(other => other.PhoneNumber == phone && other.Id != user.Id)
            ? IdentityResult.Failed(new IdentityError { Code = Code, Description = "Another account has this mobile number." })
            : IdentityResult.Success;
}
