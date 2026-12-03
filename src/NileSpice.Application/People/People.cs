using FluentValidation;
using NileSpice.Application.Abstractions;
using NileSpice.Application.Abstractions.Identity;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Application.Accounts;
using NileSpice.Application.Messaging;
using NileSpice.Domain.Activities;
using NileSpice.Domain.Common;
using NileSpice.Domain.Users;

namespace NileSpice.Application.People;

[RequireSignIn(Roles.Admin)]
public sealed record GetPersonQuery(int Id) : IQuery<UserDto>;

[RequireSignIn(Roles.Admin)]
public sealed record AddPersonCommand(
    string FullName, string Email, DateOnly? BirthDate, string Password, string Role, string? Photo, string? Phone = null, PhotoUpload? Upload = null)
    : ICommand<int>, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.AddPerson, Subject: FullName);
}

/// <summary>
/// Leave <see cref="NewPassword"/> empty to keep the current password. <see cref="CurrentPassword"/> is only for admins who
/// change their own email.
/// </summary>
[RequireSignIn(Roles.Admin)]
public sealed record EditPersonCommand(
    int Id, string FullName, string Email, DateOnly? BirthDate, string? Photo, string? NewPassword, string? Phone = null, PhotoUpload? Upload = null,
    string? CurrentPassword = null)
    : ICommand, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.EditPerson, Subject: FullName);
}

/// <summary>These return the person's name.</summary>
[RequireSignIn(Roles.Admin)]
public sealed record ChangeRoleCommand(int Id, string Role) : ICommand<string>, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.ChangeRole, Subject: result.Name());
}

[RequireSignIn(Roles.Admin)]
public sealed record LockPersonCommand(int Id) : ICommand<string>, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.LockPerson, Subject: result.Name());
}

[RequireSignIn(Roles.Admin)]
public sealed record UnlockPersonCommand(int Id) : ICommand<string>, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.UnlockPerson, Subject: result.Name());
}

[RequireSignIn(Roles.Admin)]
public sealed record DeletePersonCommand(int Id) : ICommand<string>, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.DeletePerson, Subject: result.Name());
}

public static class PeopleErrors
{
    public static readonly Error Yourself = Error.Conflict("person.yourself");
    public static readonly Error OwnPassword = Error.Conflict("person.own-password");
    public static readonly Error OwnEmail = Error.Conflict("person.own-email", "Email");
    public static readonly Error UnknownRole = new("person.role.unknown", "Role");
    public static readonly Error NoLongerAdmin = Error.Forbidden("forbidden");
}

internal static class NamedResult
{
    public static string? Name(this Result result) => result is Result<string> { IsSuccess: true } named ? named.Value : null;
}

internal sealed class AddPersonValidator : AbstractValidator<AddPersonCommand>
{
    public AddPersonValidator(TimeProvider clock)
    {
        RuleFor(c => c.FullName).FullName();
        RuleFor(c => c.Email).Email();
        RuleFor(c => c.BirthDate).BirthDate(clock);
        RuleFor(c => c.Password).NewPassword();
        RuleFor(c => c.Role).Must(Roles.All.Contains).WithErrorCode(PeopleErrors.UnknownRole.Code);
        RuleFor(c => c.Photo).OptionalPhoto();
        RuleFor(c => c.Phone).OptionalPhone();
    }
}

internal sealed class EditPersonValidator : AbstractValidator<EditPersonCommand>
{
    public EditPersonValidator(TimeProvider clock)
    {
        RuleFor(c => c.FullName).FullName();
        RuleFor(c => c.Email).Email();
        RuleFor(c => c.Photo).OptionalPhoto();
        RuleFor(c => c.Phone).OptionalPhone();

        // Accounts made with Google have no date of birth.
        When(c => c.BirthDate is not null, () => RuleFor(c => c.BirthDate).BirthDate(clock));
        When(c => !string.IsNullOrEmpty(c.NewPassword), () => RuleFor(c => c.NewPassword!).NewPassword());
    }
}

internal sealed class ChangeRoleValidator : AbstractValidator<ChangeRoleCommand>
{
    public ChangeRoleValidator() => RuleFor(c => c.Role).Must(Roles.All.Contains).WithErrorCode(PeopleErrors.UnknownRole.Code);
}

/// <summary>Keeps admins from shutting everyone out of the site, themselves included.</summary>
internal sealed class PeopleGuard(IUserAccounts users, ICurrentUser me)
{
    /// <summary>
    /// Finds the person, unless it's the admin asking. A cookie can outlive a role by a minute, so this asks the database
    /// whether they still are an admin. Together that means one admin is always left.
    /// </summary>
    public async Task<Result<UserDto>> FindOtherAsync(int id, CancellationToken cancellationToken)
    {
        if (await CheckAsync(cancellationToken) is { } problem) return problem;
        if (id == me.Id) return PeopleErrors.Yourself;

        var person = await users.FindAsync(id, cancellationToken);
        return person is null ? AccountErrors.NotFound : person;
    }

    public async Task<Error?> CheckAsync(CancellationToken cancellationToken) =>
        me.Id is { } myId && await users.IsActiveInRoleAsync(myId, Roles.Admin, cancellationToken) ? null : PeopleErrors.NoLongerAdmin;
}

internal sealed class GetPersonHandler(IUserAccounts users) : IRequestHandler<GetPersonQuery, Result<UserDto>>
{
    public async Task<Result<UserDto>> Handle(GetPersonQuery request, CancellationToken cancellationToken)
    {
        var person = await users.FindAsync(request.Id, cancellationToken);
        return person is null ? AccountErrors.NotFound : person;
    }
}

internal sealed class AddPersonHandler(IUserAccounts users, PeopleGuard guard, PhotoChange photo) : IRequestHandler<AddPersonCommand, Result<int>>
{
    public async Task<Result<int>> Handle(AddPersonCommand request, CancellationToken cancellationToken)
    {
        if (await guard.CheckAsync(cancellationToken) is { } problem) return problem;

        return await photo.ApplyAsync(request.Upload, request.Photo, oldLink: null, link =>
        {
            var user = new NewUser(request.FullName, request.Email, request.BirthDate, link, request.Role, PhoneNumber.Normalize(request.Phone));
            return users.CreateAsync(user, request.Password, cancellationToken);
        }, cancellationToken);
    }
}

internal sealed class EditPersonHandler(IUserAccounts users, ISignInService signIn, ICurrentUser me, PeopleGuard guard, PhotoChange photo)
    : IRequestHandler<EditPersonCommand, Result>
{
    public async Task<Result> Handle(EditPersonCommand request, CancellationToken cancellationToken)
    {
        if (await guard.CheckAsync(cancellationToken) is { } problem) return Result.Failure(problem);

        // Their own password needs the current one, so nobody can change it on a computer left signed in.
        var isMe = request.Id == me.Id;
        if (isMe && !string.IsNullOrEmpty(request.NewPassword)) return Result.Failure(PeopleErrors.OwnPassword);

        var person = await users.FindAsync(request.Id, cancellationToken);
        if (person is null) return Result.Failure(AccountErrors.NotFound);

        // So does their own email: whoever gets the emails can ask for a new password.
        if (isMe && !string.Equals(request.Email.Trim(), person.Email, StringComparison.OrdinalIgnoreCase))
        {
            if (!person.HasPassword) return Result.Failure(PeopleErrors.OwnEmail);
            if (!await users.CheckPasswordAsync(request.Id, request.CurrentPassword, cancellationToken)) return Result.Failure(AccountErrors.CurrentPasswordWrong);
        }

        var updated = await photo.ApplyAsync(request.Upload, request.Photo, person.Photo, link =>
        {
            var changes = new UserChanges(request.FullName, request.Email, request.BirthDate, link, PhoneNumber.Normalize(request.Phone));
            return users.UpdateAsync(request.Id, changes, cancellationToken);
        }, cancellationToken);
        if (updated.IsFailure) return updated;

        if (isMe) await signIn.RefreshAsync(request.Id, cancellationToken);
        return string.IsNullOrEmpty(request.NewPassword) ? updated : await users.ReplacePasswordAsync(request.Id, request.NewPassword, cancellationToken);
    }
}

internal sealed class ChangeRoleHandler(IUserAccounts users, PeopleGuard guard) : IRequestHandler<ChangeRoleCommand, Result<string>>
{
    public async Task<Result<string>> Handle(ChangeRoleCommand request, CancellationToken cancellationToken)
    {
        var person = await guard.FindOtherAsync(request.Id, cancellationToken);
        if (person.IsFailure) return Result<string>.Failure(person.Errors);

        var changed = await users.SetRoleAsync(request.Id, request.Role, cancellationToken);
        return changed.IsSuccess ? person.Value.FullName : Result<string>.Failure(changed.Errors);
    }
}

internal sealed class LockPersonHandler(IUserAccounts users, PeopleGuard guard) : IRequestHandler<LockPersonCommand, Result<string>>
{
    public async Task<Result<string>> Handle(LockPersonCommand request, CancellationToken cancellationToken)
    {
        var person = await guard.FindOtherAsync(request.Id, cancellationToken);
        if (person.IsFailure) return Result<string>.Failure(person.Errors);

        var locked = await users.SetLockedAsync(request.Id, true, cancellationToken);
        return locked.IsSuccess ? person.Value.FullName : Result<string>.Failure(locked.Errors);
    }
}

internal sealed class UnlockPersonHandler(IUserAccounts users, PeopleGuard guard) : IRequestHandler<UnlockPersonCommand, Result<string>>
{
    public async Task<Result<string>> Handle(UnlockPersonCommand request, CancellationToken cancellationToken)
    {
        var person = await guard.FindOtherAsync(request.Id, cancellationToken);
        if (person.IsFailure) return Result<string>.Failure(person.Errors);

        var unlocked = await users.SetLockedAsync(request.Id, false, cancellationToken);
        return unlocked.IsSuccess ? person.Value.FullName : Result<string>.Failure(unlocked.Errors);
    }
}

internal sealed class DeletePersonHandler(IUserAccounts users, PeopleGuard guard, PhotoChange photo) : IRequestHandler<DeletePersonCommand, Result<string>>
{
    public async Task<Result<string>> Handle(DeletePersonCommand request, CancellationToken cancellationToken)
    {
        var person = await guard.FindOtherAsync(request.Id, cancellationToken);
        if (person.IsFailure) return Result<string>.Failure(person.Errors);

        var deleted = await users.DeleteAsync(request.Id, cancellationToken);
        if (deleted.IsFailure) return Result<string>.Failure(deleted.Errors);

        await photo.ForgetAsync(person.Value.Photo);
        return person.Value.FullName;
    }
}
