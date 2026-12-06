using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Application.People;
using NileSpice.Domain.Common;
using NileSpice.Domain.Users;
using NileSpice.Web.Identity;
using NileSpice.Web.Localization;
using NileSpice.Web.Models;

namespace NileSpice.Web.Controllers;

/// <summary>Where admins manage every account: admins, employees and customers.</summary>
[Route("dashboard/users")]
[Authorize(Policy = nameof(Permission.SeePeople))]
public sealed class PeopleController(ISender sender, IStringLocalizer<UiText> text, IStringLocalizer<ErrorText> errors)
    : AppController(sender, text, errors)
{
    [HttpGet("add")]
    [Authorize(Policy = nameof(Permission.EditPeople))]
    public IActionResult Add() => View(new AddPersonForm());

    [HttpPost("add")]
    [Authorize(Policy = nameof(Permission.EditPeople))]
    public async Task<IActionResult> Add(AddPersonForm form, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return View(form);

        var result = await Sender.Send(
            new AddPersonCommand(form.FullName, form.Email, form.BirthDate, form.Password, form.Role, form.Photo, form.Phone, form.Upload()), cancellationToken);
        if (result.IsFailure)
        {
            if (Refusal(result) is { } refusal) return refusal;
            AddErrors(result);
            return View(form);
        }

        Notify(Text["{0} has an account now.", form.FullName]);
        return ShowPerson(result.Value);
    }

    [HttpGet("{id:guid}/edit")]
    [Authorize(Policy = nameof(Permission.EditPeople))]
    public async Task<IActionResult> Edit(Guid id, CancellationToken cancellationToken)
    {
        var person = await Sender.Send(new GetPersonQuery(id), cancellationToken);
        return person.IsSuccess ? View(EditPersonForm.From(person.Value)) : Refusal(person) ?? BadRequest();
    }

    [HttpPost("{id:guid}/edit")]
    [Authorize(Policy = nameof(Permission.EditPeople))]
    public async Task<IActionResult> Edit(Guid id, EditPersonForm form, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return View(form);

        var result = await Sender.Send(
            new EditPersonCommand(id, form.FullName, form.Email, form.BirthDate, form.Photo, form.NewPassword, form.Phone, form.Upload(), form.CurrentPassword),
            cancellationToken);
        if (result.IsFailure)
        {
            if (Refusal(result) is { } refusal) return refusal;
            AddErrors(result, ("Password", nameof(form.NewPassword)));
            return View(form);
        }

        Notify(Text["{0}: details saved.", form.FullName]);
        return ShowPerson(id);
    }

    [HttpPost("{id:guid}/role")]
    public async Task<IActionResult> Role(Guid id, string? role, CancellationToken cancellationToken)
    {
        var result = await Sender.Send(new ChangeRoleCommand(id, role ?? ""), cancellationToken);
        return Finish(result, name => Text["{0} has a new role now.", name], ShowPerson(id));
    }

    [HttpPost("{id:guid}/lock")]
    public async Task<IActionResult> Lock(Guid id, CancellationToken cancellationToken)
    {
        var result = await Sender.Send(new LockPersonCommand(id), cancellationToken);
        return Finish(result, name => Text["{0} can't sign in anymore.", name], ShowPerson(id));
    }

    [HttpPost("{id:guid}/unlock")]
    public async Task<IActionResult> Unlock(Guid id, CancellationToken cancellationToken)
    {
        var result = await Sender.Send(new UnlockPersonCommand(id), cancellationToken);
        return Finish(result, name => Text["{0} can sign in again.", name], ShowPerson(id));
    }

    [HttpPost("{id:guid}/delete")]
    [Authorize(Policy = nameof(Permission.EditPeople))]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await Sender.Send(new DeletePersonCommand(id), cancellationToken);
        return Finish(result, name => Text["{0}'s account is deleted.", name], result.IsSuccess ? LocalRedirect("/dashboard/users") : ShowPerson(id));
    }

    private IActionResult Finish(Result<string> result, Func<string, string> notice, IActionResult next)
    {
        if (Refusal(result) is { } refusal) return refusal;

        if (result.IsSuccess) Notify(notice(result.Value));
        else NotifyProblem(result);
        return next;
    }

    private IActionResult ShowPerson(Guid id) => LocalRedirect($"/dashboard/users/{id}");
}
