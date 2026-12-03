using FluentValidation;
using NileSpice.Application.Abstractions;
using NileSpice.Application.Abstractions.Identity;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Domain.Activities;
using NileSpice.Domain.Common;

namespace NileSpice.Application.Accounts;

public sealed record ForgotPasswordCommand(string Email, string ResetPageUrl, Language Language) : ICommand, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.PasswordResetRequest, Email: Email);
}

public sealed record ResetPasswordCommand(string Email, string Token, string NewPassword) : ICommand, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.PasswordReset, Email: Email);
}

internal sealed class ForgotPasswordValidator : AbstractValidator<ForgotPasswordCommand>
{
    public ForgotPasswordValidator() => RuleFor(c => c.Email).Email();
}

internal sealed class ResetPasswordValidator : AbstractValidator<ResetPasswordCommand>
{
    public ResetPasswordValidator() => RuleFor(c => c.NewPassword).NewPassword();
}

internal sealed class ForgotPasswordHandler(IPasswordRecovery recovery, IAccountEmails emails) : IRequestHandler<ForgotPasswordCommand, Result>
{
    /// <summary>Always succeeds, so nobody can use this page to find out which emails have accounts.</summary>
    public async Task<Result> Handle(ForgotPasswordCommand request, CancellationToken cancellationToken)
    {
        var issued = await recovery.CreateTokenAsync(request.Email, cancellationToken);
        if (issued is var (user, token))
        {
            var link = $"{request.ResetPageUrl}?email={Uri.EscapeDataString(user.Email)}&token={Uri.EscapeDataString(token)}";
            await emails.SendPasswordResetAsync(user.FullName, user.Email, link, request.Language, cancellationToken);
        }

        return Result.Success();
    }
}

internal sealed class ResetPasswordHandler(IPasswordRecovery recovery) : IRequestHandler<ResetPasswordCommand, Result>
{
    public Task<Result> Handle(ResetPasswordCommand request, CancellationToken cancellationToken) =>
        recovery.ResetAsync(request.Email, request.Token, request.NewPassword, cancellationToken);
}
