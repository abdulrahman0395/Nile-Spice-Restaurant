using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Application.Menu;
using NileSpice.Domain.Users;
using NileSpice.Web.Identity;
using NileSpice.Web.Localization;
using NileSpice.Web.Models;

namespace NileSpice.Web.Controllers;

[Route("menu/courses")]
[Authorize(Policy = nameof(Permission.EditMenu))]
public sealed class CoursesController(
    ISender sender, IStringLocalizer<UiText> text, IStringLocalizer<ErrorText> errors, ITextFormat format)
    : AppController(sender, text, errors)
{
    private static readonly (string, string) NameField = ("Name", nameof(CourseForm.NameEn));

    [HttpGet("")]
    public Task<IActionResult> Index(CancellationToken cancellationToken) => ShowList(new CourseForm(), cancellationToken);

    [HttpPost("")]
    public async Task<IActionResult> Add(CourseForm form, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return await ShowList(form, cancellationToken);

        var result = await Sender.Send(new AddCourseCommand(form.ToName()), cancellationToken);
        if (result.IsFailure)
        {
            if (Refusal(result) is { } refusal) return refusal;
            AddErrors(result, NameField);
            return await ShowList(form, cancellationToken);
        }

        Notify(Text["{0} added. It shows on the menu once it has a dish.", form.ToName().In(format.Language)]);
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("{id:int}/edit")]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var courses = await Sender.Send(new ListCoursesQuery(), cancellationToken);
        var course = courses.Value.SingleOrDefault(c => c.Id == id);
        return course is null ? NotFound() : View(new CourseForm { NameEn = course.Name.English, NameAr = course.Name.Arabic });
    }

    [HttpPost("{id:int}/edit")]
    public async Task<IActionResult> Edit(int id, CourseForm form, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return View(form);

        var result = await Sender.Send(new RenameCourseCommand(id, form.ToName()), cancellationToken);
        if (result.IsFailure)
        {
            if (Refusal(result) is { } refusal) return refusal;
            AddErrors(result, NameField);
            return View(form);
        }

        Notify(Text["{0} saved.", form.ToName().In(format.Language)]);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("{id:int}/move")]
    public async Task<IActionResult> Move(int id, bool up, CancellationToken cancellationToken)
    {
        var result = await Sender.Send(new MoveCourseCommand(id, up), cancellationToken);
        return result.IsSuccess ? RedirectToAction(nameof(Index)) : Refusal(result) ?? BadRequest();
    }

    [HttpPost("{id:int}/delete")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var result = await Sender.Send(new DeleteCourseCommand(id), cancellationToken);
        if (Refusal(result) is { } refusal) return refusal;

        if (result.IsSuccess) Notify(Text["{0} removed from the menu.", result.Value.In(format.Language)]);
        else NotifyProblem(result);
        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> ShowList(CourseForm form, CancellationToken cancellationToken)
    {
        var courses = await Sender.Send(new ListCoursesQuery(), cancellationToken);
        return View(nameof(Index), new CoursesPage(courses.Value, form));
    }
}
