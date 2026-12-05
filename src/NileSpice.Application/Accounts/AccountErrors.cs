using NileSpice.Domain.Common;

namespace NileSpice.Application.Accounts;

public static class AccountErrors
{
    public static readonly Error NotFound = Error.NotFound("account.not-found");
    public static readonly Error EmployeeNotFound = Error.NotFound("employee.not-found");
    public static readonly Error EmailTaken = Error.Conflict("account.email.taken", "Email");
    public static readonly Error EmailInvalid = new("account.email.invalid", "Email");
    public static readonly Error PhoneTaken = Error.Conflict("person.phone.taken", "Phone");
    public static readonly Error PasswordTooShort = new("account.password.short", "Password");
    public static readonly Error CurrentPasswordWrong = new("account.password.wrong", "CurrentPassword");
    public static readonly Error SignInFailed = new("account.sign-in.failed");
    public static readonly Error LockedOut = new("account.locked");
    public static readonly Error Blocked = new("account.blocked");
    public static readonly Error ResetLinkInvalid = new("account.reset.invalid");
    public static readonly Error ExternalFailed = new("account.external.failed");
    public static readonly Error ExternalTaken = Error.Conflict("account.external.taken");
    public static readonly Error ExternalEmailTaken = Error.Conflict("account.external.email-taken", "Email");
    public static readonly Error ExternalEmailUnconfirmed = new("account.external.unconfirmed");
    public static readonly Error LastSignInMethod = Error.Conflict("account.external.last");
    public static readonly Error Unknown = new("account.unknown");
}
