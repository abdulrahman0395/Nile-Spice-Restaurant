using FluentValidation;
using NileSpice.Application.Abstractions;
using NileSpice.Application.Abstractions.Identity;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Domain.Activities;
using NileSpice.Domain.Common;
using NileSpice.Domain.Users;

namespace NileSpice.Application.Accounts;

/// <param name="Login">An email or a mobile number.</param>
public sealed record SignInCommand(string Login, string Password, bool Remember) : ICommand, ITracked
{
    public TrackedAction Describe(Result result) => PhoneNumber.Normalize(Login) is { } phone
        ? new(ActivityKind.SignIn, Phone: phone, Method: SignInMethods.Password)
        : new(ActivityKind.SignIn, Email: Login, Method: SignInMethods.Password);
}

public sealed record SignOutCommand : ICommand, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.SignOut);
}

internal sealed class SignInValidator : AbstractValidator<SignInCommand>
{
    public SignInValidator()
    {
        RuleFor(c => c.Login).NotEmpty().WithErrorCode("account.login.required");
        RuleFor(c => c.Password).NotEmpty().WithErrorCode("account.password.required");
    }
}

internal sealed class SignInHandler(ISignInService signIn) : IRequestHandler<SignInCommand, Result>
{
    public async Task<Result> Handle(SignInCommand request, CancellationToken cancellationToken) =>
        await signIn.SignInAsync(request.Login, request.Password, request.Remember, cancellationToken) switch
        {
            SignInOutcome.SignedIn => Result.Success(),
            SignInOutcome.LockedOut => Result.Failure(AccountErrors.LockedOut),
            SignInOutcome.Blocked => Result.Failure(AccountErrors.Blocked),
            _ => Result.Failure(AccountErrors.SignInFailed)
        };
}

internal sealed class SignOutHandler(ISignInService signIn) : IRequestHandler<SignOutCommand, Result>
{
    public async Task<Result> Handle(SignOutCommand request, CancellationToken cancellationToken)
    {
        await signIn.SignOutAsync(cancellationToken);
        return Result.Success();
    }
}
