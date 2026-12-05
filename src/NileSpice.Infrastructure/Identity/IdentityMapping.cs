using Microsoft.AspNetCore.Identity;
using NileSpice.Application.Abstractions.Identity;
using NileSpice.Application.Accounts;
using NileSpice.Domain.Common;

namespace NileSpice.Infrastructure.Identity;

internal static class IdentityMapping
{
    public static UserDto ToDto(this ApplicationUser user) =>
        new(user.Id, user.FullName, user.Email ?? "", user.BirthDate, user.Photo, user.PhoneNumber, user.PasswordHash is not null);

    public static ApplicationUser ToUser(this NewUser user) => new()
    {
        FullName = user.FullName.Trim(),
        Email = user.Email.Trim(),
        UserName = user.Email.Trim(),
        BirthDate = user.BirthDate,
        Photo = user.Photo.ToNullIfEmpty(),
        PhoneNumber = user.Phone
    };

    public static string? ToNullIfEmpty(this string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    public static Result ToResult(this IdentityResult result) =>
        result.Succeeded ? Result.Success() : Result.Failure(result.ToErrors());

    public static IReadOnlyList<Error> ToErrors(this IdentityResult result)
    {
        // Email doubles as the user name, so one taken email is reported twice.
        List<Error> errors = [.. result.Errors.Select(ToError).Distinct()];
        return errors.Count > 0 ? errors : [AccountErrors.Unknown];
    }

    private static Error ToError(IdentityError error) => error.Code switch
    {
        nameof(IdentityErrorDescriber.DuplicateEmail) or nameof(IdentityErrorDescriber.DuplicateUserName) => AccountErrors.EmailTaken,
        nameof(IdentityErrorDescriber.InvalidEmail) or nameof(IdentityErrorDescriber.InvalidUserName) => AccountErrors.EmailInvalid,
        nameof(IdentityErrorDescriber.PasswordTooShort) => AccountErrors.PasswordTooShort,
        nameof(IdentityErrorDescriber.PasswordMismatch) => AccountErrors.CurrentPasswordWrong,
        nameof(IdentityErrorDescriber.InvalidToken) => AccountErrors.ResetLinkInvalid,
        nameof(IdentityErrorDescriber.LoginAlreadyAssociated) => AccountErrors.ExternalTaken,
        UniquePhoneValidator.Code => AccountErrors.PhoneTaken,
        _ => AccountErrors.Unknown
    };
}
