using FluentValidation;
using NileSpice.Application.Abstractions;
using NileSpice.Application.Abstractions.Identity;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Application.Messaging;
using NileSpice.Domain.Activities;
using NileSpice.Domain.Common;
using NileSpice.Domain.Users;

namespace NileSpice.Application.Accounts;

/// <summary>Creates a customer. The role is fixed here, so a visitor can't ask for a different one. Photos are uploaded, never linked.</summary>
public sealed record RegisterCommand(
    string FullName, string Email, DateOnly? BirthDate, string Password, string? Phone = null, PhotoUpload? Upload = null) : ICommand, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.SignUp, Email: Email, Method: SignInMethods.Password);
}

internal sealed class RegisterValidator : AbstractValidator<RegisterCommand>
{
    public RegisterValidator(TimeProvider clock)
    {
        RuleFor(c => c.FullName).FullName();
        RuleFor(c => c.Email).Email();
        RuleFor(c => c.BirthDate).BirthDate(clock);
        RuleFor(c => c.Password).NewPassword();
        RuleFor(c => c.Phone).OptionalPhone();
    }
}

internal sealed class RegisterHandler(IUserAccounts users, ISignInService signIn, PhotoChange photo) : IRequestHandler<RegisterCommand, Result>
{
    public async Task<Result> Handle(RegisterCommand request, CancellationToken cancellationToken)
    {
        var created = await photo.ApplyAsync(request.Upload, link: null, oldLink: null, link =>
        {
            var user = new NewUser(request.FullName, request.Email, request.BirthDate, link, Roles.Customer, PhoneNumber.Normalize(request.Phone));
            return users.CreateAsync(user, request.Password, cancellationToken);
        }, cancellationToken);
        if (created.IsFailure) return Result.Failure(created.Errors);

        await signIn.SignInAsync(created.Value, cancellationToken);
        return Result.Success();
    }
}
