using FluentValidation;
using NileSpice.Application.Abstractions;
using NileSpice.Application.Abstractions.Identity;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Domain.Activities;
using NileSpice.Domain.Common;

namespace NileSpice.Application.Accounts;

public sealed record SignInCommand(string Email, string Password, bool Remember) : ICommand, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.SignIn, Email: Email, Method: SignInMethods.Password);
}

public sealed record SignOutCommand : ICommand, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.SignOut);
}

internal sealed class SignInValidator : AbstractValidator<SignInCommand>
{
    public SignInValidator()
    {
        RuleFor(c => c.Email).NotEmpty().WithErrorCode("account.email.required");
        RuleFor(c => c.Password).NotEmpty().WithErrorCode("account.password.required");
    }
}

internal sealed class SignInHandler(ISignInService signIn) : IRequestHandler<SignInCommand, Result>
{
    public async Task<Result> Handle(SignInCommand request, CancellationToken cancellationToken) =>
        await signIn.SignInAsync(request.Email, request.Password, request.Remember, cancellationToken) switch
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
