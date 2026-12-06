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

[RequireSignIn(Permission.EditPeople)]
public sealed record GetPersonQuery(Guid Id) : IQuery<UserDto>;

[RequireSignIn(Permission.EditPeople)]
public sealed record AddPersonCommand(
    string FullName, string Email, DateOnly? BirthDate, string Password, string Role, string? Photo, string? Phone = null, PhotoUpload? Upload = null)
    : ICommand<Guid>, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.AddPerson, Subject: FullName);
}

/// <summary>
/// Leave <see cref="NewPassword"/> empty to keep the current password. <see cref="CurrentPassword"/> is only for owners who
/// change their own email.
/// </summary>
[RequireSignIn(Permission.EditPeople)]
public sealed record EditPersonCommand(
    Guid Id, string FullName, string Email, DateOnly? BirthDate, string? Photo, string? NewPassword, string? Phone = null, PhotoUpload? Upload = null,
    string? CurrentPassword = null)
    : ICommand, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.EditPerson, Subject: FullName);
}

/// <summary>These return the person's name.</summary>
[RequireSignIn(Permission.SeePeople)]
public sealed record ChangeRoleCommand(Guid Id, string Role) : ICommand<string>, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.ChangeRole, Subject: result.Name());
}

[RequireSignIn(Permission.SeePeople)]
public sealed record LockPersonCommand(Guid Id) : ICommand<string>, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.LockPerson, Subject: result.Name());
}

[RequireSignIn(Permission.SeePeople)]
public sealed record UnlockPersonCommand(Guid Id) : ICommand<string>, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.UnlockPerson, Subject: result.Name());
}

[RequireSignIn(Permission.EditPeople)]
public sealed record DeletePersonCommand(Guid Id) : ICommand<string>, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.DeletePerson, Subject: result.Name());
}

public static class PeopleErrors
{
    public static readonly Error Yourself = Error.Conflict("person.yourself");
    public static readonly Error OwnPassword = Error.Conflict("person.own-password");
    public static readonly Error OwnEmail = Error.Conflict("person.own-email", "Email");
    public static readonly Error UnknownRole = new("person.role.unknown", "Role");
    public static readonly Error NotAllowed = Error.Forbidden("forbidden");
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

/// <summary>Someone else's account, with their role and the role of whoever is asking.</summary>
internal sealed record OtherPerson(UserDto Person, string Role, string MyRole);

/// <summary>Keeps staff from shutting everyone out of the site, themselves included.</summary>
internal sealed class PeopleGuard(IUserAccounts users, ICurrentUser me)
{
    /// <summary>
    /// Finds the person, unless it's the one asking. It also asks the database for the asker's role now, so a role taken
    /// away a moment ago no longer counts. Together that means one owner is always left.
    /// </summary>
    public async Task<Result<OtherPerson>> FindOtherAsync(Guid id, Permission permission, CancellationToken cancellationToken)
    {
        if (await MyRoleAsync(permission, cancellationToken) is not { } mine) return PeopleErrors.NotAllowed;
        if (id == me.Id) return PeopleErrors.Yourself;

        var person = await users.FindAsync(id, cancellationToken);
        if (person is null) return AccountErrors.NotFound;
        return new OtherPerson(person, await users.FindRoleAsync(id, cancellationToken) ?? Roles.Customer, mine);
    }

    /// <summary>Someone on the staff the asker may edit and remove. For a manager, only the crew.</summary>
    public async Task<Result<OtherPerson>> FindTeamMemberAsync(Guid id, CancellationToken cancellationToken)
    {
        var other = await FindOtherAsync(id, Permission.ManageTeam, cancellationToken);
        if (other.IsFailure) return other.Errors.Contains(PeopleErrors.NotAllowed) ? other : AccountErrors.EmployeeNotFound;
        return Access.TeamRolesFor(other.Value.MyRole).Contains(other.Value.Role) ? other : AccountErrors.EmployeeNotFound;
    }

    public async Task<Error?> CheckAsync(Permission permission, CancellationToken cancellationToken) =>
        await MyRoleAsync(permission, cancellationToken) is null ? PeopleErrors.NotAllowed : null;

    /// <summary>The asker's role, while it still allows this.</summary>
    public async Task<string?> MyRoleAsync(Permission permission, CancellationToken cancellationToken) =>
        me.Id is { } myId && await users.FindActiveRoleAsync(myId, cancellationToken) is { } role && Access.Allows(role, permission) ? role : null;
}

internal sealed class GetPersonHandler(IUserAccounts users) : IRequestHandler<GetPersonQuery, Result<UserDto>>
{
    public async Task<Result<UserDto>> Handle(GetPersonQuery request, CancellationToken cancellationToken)
    {
        var person = await users.FindAsync(request.Id, cancellationToken);
        return person is null ? AccountErrors.NotFound : person;
    }
}

internal sealed class AddPersonHandler(IUserAccounts users, PeopleGuard guard, PhotoChange photo) : IRequestHandler<AddPersonCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddPersonCommand request, CancellationToken cancellationToken)
    {
        if (await guard.CheckAsync(Permission.EditPeople, cancellationToken) is { } problem) return problem;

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
        if (await guard.CheckAsync(Permission.EditPeople, cancellationToken) is { } problem) return Result.Failure(problem);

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
        var other = await guard.FindOtherAsync(request.Id, Permission.SeePeople, cancellationToken);
        if (other.IsFailure) return Result<string>.Failure(other.Errors);
        var (person, role, mine) = other.Value;
        if (!Access.CanMove(mine, role, request.Role)) return PeopleErrors.NotAllowed;

        var changed = await users.SetRoleAsync(request.Id, request.Role, cancellationToken);
        return changed.IsSuccess ? person.FullName : Result<string>.Failure(changed.Errors);
    }
}

internal sealed class LockPersonHandler(IUserAccounts users, PeopleGuard guard) : IRequestHandler<LockPersonCommand, Result<string>>
{
    public async Task<Result<string>> Handle(LockPersonCommand request, CancellationToken cancellationToken)
    {
        var other = await guard.FindOtherAsync(request.Id, Permission.SeePeople, cancellationToken);
        if (other.IsFailure) return Result<string>.Failure(other.Errors);
        if (!Access.CanLock(other.Value.MyRole, other.Value.Role)) return PeopleErrors.NotAllowed;

        var locked = await users.SetLockedAsync(request.Id, true, cancellationToken);
        return locked.IsSuccess ? other.Value.Person.FullName : Result<string>.Failure(locked.Errors);
    }
}

internal sealed class UnlockPersonHandler(IUserAccounts users, PeopleGuard guard) : IRequestHandler<UnlockPersonCommand, Result<string>>
{
    public async Task<Result<string>> Handle(UnlockPersonCommand request, CancellationToken cancellationToken)
    {
        var other = await guard.FindOtherAsync(request.Id, Permission.SeePeople, cancellationToken);
        if (other.IsFailure) return Result<string>.Failure(other.Errors);
        if (!Access.CanLock(other.Value.MyRole, other.Value.Role)) return PeopleErrors.NotAllowed;

        var unlocked = await users.SetLockedAsync(request.Id, false, cancellationToken);
        return unlocked.IsSuccess ? other.Value.Person.FullName : Result<string>.Failure(unlocked.Errors);
    }
}

internal sealed class DeletePersonHandler(IUserAccounts users, PeopleGuard guard, PhotoChange photo) : IRequestHandler<DeletePersonCommand, Result<string>>
{
    public async Task<Result<string>> Handle(DeletePersonCommand request, CancellationToken cancellationToken)
    {
        var other = await guard.FindOtherAsync(request.Id, Permission.EditPeople, cancellationToken);
        if (other.IsFailure) return Result<string>.Failure(other.Errors);
        var person = other.Value.Person;

        var deleted = await users.DeleteAsync(request.Id, cancellationToken);
        if (deleted.IsFailure) return Result<string>.Failure(deleted.Errors);

        await photo.ForgetAsync(person.Photo);
        return person.FullName;
    }
}
