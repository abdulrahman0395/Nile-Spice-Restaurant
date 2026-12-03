using FluentValidation;
using NileSpice.Domain.Common;
using NileSpice.Domain.Users;

namespace NileSpice.Application.Accounts;

/// <summary>Rules shared by every form that deals with people.</summary>
internal static class AccountRules
{
    public const int MinPasswordLength = 8;
    private const int MaxPasswordLength = 128;
    private const int MaxNameLength = 100;
    private const int MaxEmailLength = 256;
    private const int OldestAge = 120;

    public static void FullName<T>(this IRuleBuilder<T, string> rule) => rule
        .NotEmpty().WithErrorCode("person.name.required")
        .MaximumLength(MaxNameLength).WithErrorCode("person.name.too-long");

    public static void Email<T>(this IRuleBuilderInitial<T, string> rule) => rule
        .Cascade(CascadeMode.Stop)
        .NotEmpty().WithErrorCode("account.email.required")
        .MaximumLength(MaxEmailLength).WithErrorCode(AccountErrors.EmailInvalid.Code)
        .EmailAddress().WithErrorCode(AccountErrors.EmailInvalid.Code);

    public static void NewPassword<T>(this IRuleBuilderInitial<T, string> rule) => rule
        .Cascade(CascadeMode.Stop)
        .NotEmpty().WithErrorCode("account.password.required")
        .MinimumLength(MinPasswordLength).WithErrorCode(AccountErrors.PasswordTooShort.Code)
        .MaximumLength(MaxPasswordLength).WithErrorCode("account.password.long");

    public static void BirthDate<T>(this IRuleBuilderInitial<T, DateOnly?> rule, TimeProvider clock) => rule
        .Cascade(CascadeMode.Stop)
        .NotNull().WithErrorCode("person.birth-date.required")
        .Must(date =>
        {
            var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
            return date <= today && date >= today.AddYears(-OldestAge);
        }).WithErrorCode("person.birth-date.range");

    public static void OptionalPhoto<T>(this IRuleBuilder<T, string?> rule) => rule
        .Must(link => string.IsNullOrWhiteSpace(link) || PhotoLink.IsValid(link)).WithErrorCode("photo.invalid");

    public static void OptionalPhone<T>(this IRuleBuilder<T, string?> rule) => rule
        .Must(phone => string.IsNullOrWhiteSpace(phone) || PhoneNumber.IsValid(phone)).WithErrorCode("person.phone.invalid");
}
