using FluentValidation;
using NileSpice.Application.Abstractions;
using NileSpice.Application.Abstractions.Identity;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Application.Accounts;
using NileSpice.Application.Messaging;
using NileSpice.Domain.Activities;
using NileSpice.Domain.Common;
using NileSpice.Domain.Users;

namespace NileSpice.Application.Team;

[RequireSignIn(Roles.Admin, Roles.Employee)]
public sealed record GetTeamQuery : IQuery<IReadOnlyList<UserDto>>;

[RequireSignIn(Roles.Admin)]
public sealed record GetEmployeeQuery(int Id) : IQuery<UserDto>;

[RequireSignIn(Roles.Admin)]
public sealed record AddEmployeeCommand(
    string FullName, string Email, DateOnly? BirthDate, string Password, string? Photo, string? Phone = null, PhotoUpload? Upload = null) : ICommand, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.AddEmployee, Subject: FullName);
}

/// <summary>Leave <see cref="NewPassword"/> empty to keep the current password.</summary>
[RequireSignIn(Roles.Admin)]
public sealed record EditEmployeeCommand(
    int Id, string FullName, string Email, DateOnly? BirthDate, string? Photo, string? NewPassword, string? Phone = null, PhotoUpload? Upload = null)
    : ICommand, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.EditEmployee, Subject: FullName);
}

[RequireSignIn(Roles.Admin)]
public sealed record DeleteEmployeeCommand(int Id) : ICommand<string>, ITracked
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

internal sealed class GetTeamHandler(IUserAccounts users) : IRequestHandler<GetTeamQuery, Result<IReadOnlyList<UserDto>>>
{
    public async Task<Result<IReadOnlyList<UserDto>>> Handle(GetTeamQuery request, CancellationToken cancellationToken) =>
        Result<IReadOnlyList<UserDto>>.Success(await users.ListInRoleAsync(Roles.Employee, cancellationToken));
}

internal sealed class GetEmployeeHandler(IUserAccounts users) : IRequestHandler<GetEmployeeQuery, Result<UserDto>>
{
    public async Task<Result<UserDto>> Handle(GetEmployeeQuery request, CancellationToken cancellationToken)
    {
        var employee = await users.FindInRoleAsync(request.Id, Roles.Employee, cancellationToken);
        return employee is null ? AccountErrors.EmployeeNotFound : employee;
    }
}

internal sealed class AddEmployeeHandler(IUserAccounts users, PhotoChange photo) : IRequestHandler<AddEmployeeCommand, Result>
{
    public async Task<Result> Handle(AddEmployeeCommand request, CancellationToken cancellationToken) =>
        await photo.ApplyAsync(request.Upload, request.Photo, oldLink: null, link =>
        {
            var user = new NewUser(request.FullName, request.Email, request.BirthDate, link, Roles.Employee, PhoneNumber.Normalize(request.Phone));
            return users.CreateAsync(user, request.Password, cancellationToken);
        }, cancellationToken);
}

internal sealed class EditEmployeeHandler(IUserAccounts users, PhotoChange photo) : IRequestHandler<EditEmployeeCommand, Result>
{
    public async Task<Result> Handle(EditEmployeeCommand request, CancellationToken cancellationToken)
    {
        // Looking the person up by role stops this form from being used on admins or customers.
        var employee = await users.FindInRoleAsync(request.Id, Roles.Employee, cancellationToken);
        if (employee is null) return Result.Failure(AccountErrors.EmployeeNotFound);

        var updated = await photo.ApplyAsync(request.Upload, request.Photo, employee.Photo, link =>
        {
            var changes = new UserChanges(request.FullName, request.Email, request.BirthDate, link, PhoneNumber.Normalize(request.Phone));
            return users.UpdateAsync(request.Id, changes, cancellationToken);
        }, cancellationToken);
        if (updated.IsFailure || string.IsNullOrEmpty(request.NewPassword)) return updated;

        return await users.ReplacePasswordAsync(request.Id, request.NewPassword, cancellationToken);
    }
}

internal sealed class DeleteEmployeeHandler(IUserAccounts users, PhotoChange photo) : IRequestHandler<DeleteEmployeeCommand, Result<string>>
{
    public async Task<Result<string>> Handle(DeleteEmployeeCommand request, CancellationToken cancellationToken)
    {
        var employee = await users.FindInRoleAsync(request.Id, Roles.Employee, cancellationToken);
        if (employee is null) return AccountErrors.EmployeeNotFound;

        var deleted = await users.DeleteAsync(request.Id, cancellationToken);
        if (deleted.IsFailure) return Result<string>.Failure(deleted.Errors);

        await photo.ForgetAsync(employee.Photo);
        return employee.FullName;
    }
}
