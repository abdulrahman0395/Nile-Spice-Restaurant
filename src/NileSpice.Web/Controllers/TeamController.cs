using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Application.Team;
using NileSpice.Domain.Users;
using NileSpice.Web.Identity;
using NileSpice.Web.Localization;
using NileSpice.Web.Models;

namespace NileSpice.Web.Controllers;

[Route("team")]
[Authorize(Policy = nameof(Permission.SeeStaffPages))]
public sealed class TeamController(ISender sender, IStringLocalizer<UiText> text, IStringLocalizer<ErrorText> errors)
    : AppController(sender, text, errors)
{
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var team = await Sender.Send(new GetTeamQuery(), cancellationToken);
        return team.IsSuccess ? View(team.Value) : Forbid();
    }

    [HttpGet("{id:guid}")]
    [Authorize(Policy = nameof(Permission.ManageTeam))]
    public async Task<IActionResult> Details(Guid id, CancellationToken cancellationToken)
    {
        var employee = await Sender.Send(new GetEmployeeQuery(id), cancellationToken);
        return employee.IsSuccess ? View(employee.Value) : Refusal(employee) ?? BadRequest();
    }

    [HttpGet("add")]
    [Authorize(Policy = nameof(Permission.ManageTeam))]
    public IActionResult Add() => View(new AddEmployeeForm());

    [HttpPost("add")]
    [Authorize(Policy = nameof(Permission.ManageTeam))]
    public async Task<IActionResult> Add(AddEmployeeForm form, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return View(form);

        var result = await Sender.Send(
            new AddEmployeeCommand(form.FullName, form.Email, form.BirthDate, form.Password, form.Role, form.Photo, form.Phone, form.Upload()), cancellationToken);
        if (result.IsFailure)
        {
            if (Refusal(result) is { } refusal) return refusal;
            AddErrors(result);
            return View(form);
        }

        Notify(Text["{0} added to the team.", form.FullName]);
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("{id:guid}/edit")]
    [Authorize(Policy = nameof(Permission.ManageTeam))]
    public async Task<IActionResult> Edit(Guid id, CancellationToken cancellationToken)
    {
        var employee = await Sender.Send(new GetEmployeeQuery(id), cancellationToken);
        return employee.IsSuccess ? View(EditEmployeeForm.From(employee.Value.Person)) : Refusal(employee) ?? BadRequest();
    }

    [HttpPost("{id:guid}/edit")]
    [Authorize(Policy = nameof(Permission.ManageTeam))]
    public async Task<IActionResult> Edit(Guid id, EditEmployeeForm form, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return View(form);

        var result = await Sender.Send(
            new EditEmployeeCommand(id, form.FullName, form.Email, form.BirthDate, form.Photo, form.NewPassword, form.Phone, form.Upload()), cancellationToken);
        if (result.IsFailure)
        {
            if (Refusal(result) is { } refusal) return refusal;
            AddErrors(result, ("Password", nameof(form.NewPassword)));
            return View(form);
        }

        Notify(Text["{0}: details saved.", form.FullName]);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("{id:guid}/delete")]
    [Authorize(Policy = nameof(Permission.ManageTeam))]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await Sender.Send(new DeleteEmployeeCommand(id), cancellationToken);
        if (result.IsFailure) return Refusal(result) ?? BadRequest();

        Notify(Text["{0} removed from the team.", result.Value]);
        return RedirectToAction(nameof(Index));
    }
}
