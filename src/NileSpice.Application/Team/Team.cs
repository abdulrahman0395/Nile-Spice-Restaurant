using FluentValidation;
using NileSpice.Application.Abstractions;
using NileSpice.Application.Abstractions.Identity;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Application.Accounts;
using NileSpice.Application.Messaging;
using NileSpice.Application.People;
using NileSpice.Domain.Activities;
using NileSpice.Domain.Common;
using NileSpice.Domain.Users;

namespace NileSpice.Application.Team;

[RequireSignIn(Permission.SeeStaffPages)]
public sealed record GetTeamQuery : IQuery<IReadOnlyList<TeamMember>>;

public sealed record TeamMember(UserDto Person, string Role);

[RequireSignIn(Permission.ManageTeam)]
public sealed record GetEmployeeQuery(Guid Id) : IQuery<TeamMember>;

[RequireSignIn(Permission.ManageTeam)]
public sealed record AddEmployeeCommand(
    string FullName, string Email, DateOnly? BirthDate, string Password, string Role, string? Photo, string? Phone = null, PhotoUpload? Upload = null)
    : ICommand, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.AddEmployee, Subject: FullName);
}

/// <summary>Leave <see cref="NewPassword"/> empty to keep the current password.</summary>
[RequireSignIn(Permission.ManageTeam)]
public sealed record EditEmployeeCommand(
    Guid Id, string FullName, string Email, DateOnly? BirthDate, string? Photo, string? NewPassword, string? Phone = null, PhotoUpload? Upload = null)
    : ICommand, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.EditEmployee, Subject: FullName);
}

[RequireSignIn(Permission.ManageTeam)]
public sealed record DeleteEmployeeCommand(Guid Id) : ICommand<string>, ITracked
{
    public TrackedAction Describe(Result result) =>
        new(ActivityKind.DeleteEmployee, Subject: result is Result<string> { IsSuccess: true } deleted ? deleted.Value : null);
}

internal sealed class AddEmployeeValidator : AbstractValidator<AddEmployeeCommand>
{
    public AddEmployeeValidator(TimeProvider clock)
    {
        RuleFor(c => c.FullName).FullName();
        RuleFor(c => c.Email).Email();
        RuleFor(c => c.BirthDate).BirthDate(clock);
        RuleFor(c => c.Password).NewPassword();
        RuleFor(c => c.Role).Must(Roles.Staff.Contains).WithErrorCode(PeopleErrors.UnknownRole.Code);
        RuleFor(c => c.Photo).OptionalPhoto();
        RuleFor(c => c.Phone).OptionalPhone();
    }
}

internal sealed class EditEmployeeValidator : AbstractValidator<EditEmployeeCommand>
{
    public EditEmployeeValidator(TimeProvider clock)
    {
        RuleFor(c => c.FullName).FullName();
        RuleFor(c => c.Email).Email();
        RuleFor(c => c.BirthDate).BirthDate(clock);
        RuleFor(c => c.Photo).OptionalPhoto();
        RuleFor(c => c.Phone).OptionalPhone();
        When(c => !string.IsNullOrEmpty(c.NewPassword), () => RuleFor(c => c.NewPassword!).NewPassword());
    }
}

internal sealed class GetTeamHandler(IUserAccounts users) : IRequestHandler<GetTeamQuery, Result<IReadOnlyList<TeamMember>>>
{
    public async Task<Result<IReadOnlyList<TeamMember>>> Handle(GetTeamQuery request, CancellationToken cancellationToken)
    {
        List<TeamMember> team = [];
        foreach (var role in Roles.Staff)
        {
            team.AddRange((await users.ListInRoleAsync(role, cancellationToken)).Select(person => new TeamMember(person, role)));
        }

        return team;
    }
}

internal sealed class GetEmployeeHandler(PeopleGuard guard) : IRequestHandler<GetEmployeeQuery, Result<TeamMember>>
{
    public async Task<Result<TeamMember>> Handle(GetEmployeeQuery request, CancellationToken cancellationToken)
    {
        var member = await guard.FindTeamMemberAsync(request.Id, cancellationToken);
        return member.IsSuccess ? new TeamMember(member.Value.Person, member.Value.Role) : Result<TeamMember>.Failure(member.Errors);
    }
}

internal sealed class AddEmployeeHandler(IUserAccounts users, PeopleGuard guard, PhotoChange photo) : IRequestHandler<AddEmployeeCommand, Result>
{
    public async Task<Result> Handle(AddEmployeeCommand request, CancellationToken cancellationToken)
    {
        // A manager can't make anyone a manager or an owner.
        var mine = await guard.MyRoleAsync(Permission.ManageTeam, cancellationToken);
        if (mine is null || !Access.TeamRolesFor(mine).Contains(request.Role)) return Result.Failure(PeopleErrors.NotAllowed);

        return await photo.ApplyAsync(request.Upload, request.Photo, oldLink: null, link =>
        {
            var user = new NewUser(request.FullName, request.Email, request.BirthDate, link, request.Role, PhoneNumber.Normalize(request.Phone));
            return users.CreateAsync(user, request.Password, cancellationToken);
        }, cancellationToken);
    }
}

internal sealed class EditEmployeeHandler(IUserAccounts users, PeopleGuard guard, PhotoChange photo) : IRequestHandler<EditEmployeeCommand, Result>
{
    public async Task<Result> Handle(EditEmployeeCommand request, CancellationToken cancellationToken)
    {
        // Only staff the asker may handle, so this form can't be used on customers, on themselves, or by a manager on a manager.
        var member = await guard.FindTeamMemberAsync(request.Id, cancellationToken);
        if (member.IsFailure) return Result.Failure(member.Errors);
        var employee = member.Value.Person;

        var updated = await photo.ApplyAsync(request.Upload, request.Photo, employee.Photo, link =>
        {
            var changes = new UserChanges(request.FullName, request.Email, request.BirthDate, link, PhoneNumber.Normalize(request.Phone));
            return users.UpdateAsync(request.Id, changes, cancellationToken);
        }, cancellationToken);
        if (updated.IsFailure || string.IsNullOrEmpty(request.NewPassword)) return updated;

        return await users.ReplacePasswordAsync(request.Id, request.NewPassword, cancellationToken);
    }
}

internal sealed class DeleteEmployeeHandler(IUserAccounts users, PeopleGuard guard, PhotoChange photo) : IRequestHandler<DeleteEmployeeCommand, Result<string>>
{
    public async Task<Result<string>> Handle(DeleteEmployeeCommand request, CancellationToken cancellationToken)
    {
        var member = await guard.FindTeamMemberAsync(request.Id, cancellationToken);
        if (member.IsFailure) return Result<string>.Failure(member.Errors);
        var employee = member.Value.Person;

        var deleted = await users.DeleteAsync(request.Id, cancellationToken);
        if (deleted.IsFailure) return Result<string>.Failure(deleted.Errors);

        await photo.ForgetAsync(employee.Photo);
        return employee.FullName;
    }
}
