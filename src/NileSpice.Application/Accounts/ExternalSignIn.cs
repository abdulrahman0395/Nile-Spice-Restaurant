using FluentValidation;
using NileSpice.Application.Abstractions;
using NileSpice.Application.Abstractions.Identity;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Application.Messaging;
using NileSpice.Domain.Activities;
using NileSpice.Domain.Common;
using NileSpice.Domain.Users;

namespace NileSpice.Application.Accounts;

/// <summary>Signs in with the Google account the person just used. False means they have no account here yet.</summary>
public sealed record ExternalSignInCommand : ICommand<bool>;

public sealed record GetPendingExternalProfileQuery : IQuery<ExternalProfile>;

public sealed record CompleteExternalSignUpCommand(string FullName, DateOnly? BirthDate, string? Phone = null) : ICommand;

[RequireSignIn]
public sealed record ConnectExternalLoginCommand : ICommand<string>, ITracked
{
    public TrackedAction Describe(Result result) =>
        new(ActivityKind.ConnectLogin, Method: result is Result<string> { IsSuccess: true } connected ? connected.Value : null);
}

[RequireSignIn]
public sealed record DisconnectExternalLoginCommand(string Provider) : ICommand, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.DisconnectLogin, Method: Provider);
}

internal sealed class CompleteExternalSignUpValidator : AbstractValidator<CompleteExternalSignUpCommand>
{
    public CompleteExternalSignUpValidator(TimeProvider clock)
    {
        RuleFor(c => c.FullName).FullName();
        RuleFor(c => c.BirthDate).BirthDate(clock);
        RuleFor(c => c.Phone).OptionalPhone();
    }
}

internal sealed class ExternalSignInHandler(IExternalLogins logins, IActivityLog activity) : IRequestHandler<ExternalSignInCommand, Result<bool>>
{
    public async Task<Result<bool>> Handle(ExternalSignInCommand request, CancellationToken cancellationToken)
    {
        var signIn = await logins.SignInAsync(cancellationToken);
        Result<bool> result = signIn.Outcome switch
        {
            ExternalSignInOutcome.SignedIn => true,
            ExternalSignInOutcome.NeedsAccount => false,
            ExternalSignInOutcome.LockedOut => AccountErrors.LockedOut,
            ExternalSignInOutcome.Blocked => AccountErrors.Blocked,
            _ => AccountErrors.ExternalFailed
        };

        if (signIn.Outcome == ExternalSignInOutcome.NeedsAccount && (await logins.GetPendingAsync(cancellationToken))?.Email is null)
        {
            result = AccountErrors.ExternalEmailUnconfirmed;
            await activity.RecordAsync(new TrackedAction(ActivityKind.SignUp, Method: signIn.Provider), result);
        }

        // The request itself doesn't say who it was, so this handler writes to the history directly.
        // A person with no account here yet hasn't signed in. Their sign-up is recorded when they finish it.
        if (signIn.Outcome != ExternalSignInOutcome.NeedsAccount)
        {
            await activity.RecordAsync(new TrackedAction(ActivityKind.SignIn, signIn.UserId, Method: signIn.Provider), result);
        }

        return result;
    }
}

internal sealed class GetPendingExternalProfileHandler(IExternalLogins logins)
    : IRequestHandler<GetPendingExternalProfileQuery, Result<ExternalProfile>>
{
    public async Task<Result<ExternalProfile>> Handle(GetPendingExternalProfileQuery request, CancellationToken cancellationToken)
    {
        var profile = await logins.GetPendingAsync(cancellationToken);
        if (profile is null) return AccountErrors.ExternalFailed;
        return profile.Email is null ? AccountErrors.ExternalEmailUnconfirmed : profile;
    }
}

internal sealed class CompleteExternalSignUpHandler(IExternalLogins logins, ISignInService signIn, IActivityLog activity)
    : IRequestHandler<CompleteExternalSignUpCommand, Result>
{
    public async Task<Result> Handle(CompleteExternalSignUpCommand request, CancellationToken cancellationToken)
    {
        var profile = await logins.GetPendingAsync(cancellationToken);
        if (profile is null) return Result.Failure(AccountErrors.ExternalFailed);
        if (profile.Email is null) return Result.Failure(AccountErrors.ExternalEmailUnconfirmed);

        // The email comes from Google and never from the form. Otherwise someone could type another person's
        // email, and still get in with their own Google after that person resets the password.
        //
        // If the email already has an account we stop here on purpose. Joining them automatically
        // would let someone who registered another person's email first get into their account.
        var user = new NewUser(request.FullName, profile.Email, request.BirthDate, profile.Photo, Roles.Customer, PhoneNumber.Normalize(request.Phone));
        var created = await logins.CreateAccountAsync(user, cancellationToken);
        await activity.RecordAsync(new TrackedAction(ActivityKind.SignUp, Email: profile.Email, Method: profile.Provider), created);
        if (created.IsFailure) return Result.Failure(created.Errors);

        await signIn.SignInAsync(created.Value, cancellationToken);
        return Result.Success();
    }
}

internal sealed class ConnectExternalLoginHandler(IExternalLogins logins, ICurrentUser currentUser)
    : IRequestHandler<ConnectExternalLoginCommand, Result<string>>
{
    public Task<Result<string>> Handle(ConnectExternalLoginCommand request, CancellationToken cancellationToken) =>
        logins.ConnectAsync(currentUser.Id!.Value, cancellationToken);
}

internal sealed class DisconnectExternalLoginHandler(IExternalLogins logins, IUserAccounts users, ISignInService signIn, ICurrentUser currentUser)
    : IRequestHandler<DisconnectExternalLoginCommand, Result>
{
    public async Task<Result> Handle(DisconnectExternalLoginCommand request, CancellationToken cancellationToken)
    {
        var id = currentUser.Id!.Value;
        var user = await users.FindAsync(id, cancellationToken);
        if (user is null) return Result.Failure(AccountErrors.NotFound);

        var connected = await logins.ListConnectedAsync(id, cancellationToken);
        if (!user.HasPassword && connected.Count <= 1) return Result.Failure(AccountErrors.LastSignInMethod);

        var removed = await logins.DisconnectAsync(id, request.Provider, cancellationToken);
        if (removed.IsSuccess) await signIn.RefreshAsync(id, cancellationToken);
        return removed;
    }
}
