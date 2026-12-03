using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Application.Menu;
using NileSpice.Domain.Common;
using NileSpice.Web.Identity;
using NileSpice.Web.Localization;
using NileSpice.Web.Models;

namespace NileSpice.Web.Controllers;

[Route("menu")]
public sealed class MenuController(
    ISender sender, IStringLocalizer<UiText> text, IStringLocalizer<ErrorText> errors, ITextFormat format)
    : AppController(sender, text, errors)
{
    private static readonly (string, string)[] FieldNames =
        [("Name", nameof(DishForm.NameEn)), ("Ingredients", nameof(DishForm.IngredientsEn))];

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var menu = await Sender.Send(new GetMenuQuery(), cancellationToken);
        return View(menu.Value);
    }

    [HttpGet("add")]
    [Authorize(Policy = Policies.Admin)]
    public Task<IActionResult> Add(CancellationToken cancellationToken) => ShowForm(new DishForm(), cancellationToken);

    [HttpPost("add")]
    [Authorize(Policy = Policies.Admin)]
    public async Task<IActionResult> Add(DishForm form, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return await ShowForm(form, cancellationToken);

        var result = await Sender.Send(new AddDishCommand(form.ToDetails(), form.Upload()), cancellationToken);
        return await Finish(result, form, "{0} added to the menu.", cancellationToken);
    }

    [HttpGet("{id:int}/edit")]
    [Authorize(Policy = Policies.Admin)]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var dish = await Sender.Send(new GetDishQuery(id), cancellationToken);
        return dish.IsSuccess ? await ShowForm(DishForm.From(dish.Value), cancellationToken) : NotFound();
    }

    [HttpPost("{id:int}/edit")]
    [Authorize(Policy = Policies.Admin)]
    public async Task<IActionResult> Edit(int id, DishForm form, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return await ShowForm(form, cancellationToken);

        var result = await Sender.Send(new EditDishCommand(id, form.ToDetails(), form.Upload()), cancellationToken);
        return await Finish(result, form, "{0} saved.", cancellationToken);
    }

    [HttpPost("{id:int}/delete")]
    [Authorize(Policy = Policies.Admin)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var result = await Sender.Send(new DeleteDishCommand(id), cancellationToken);
        if (result.IsFailure) return Refusal(result) ?? BadRequest();

        Notify(Text["{0} removed from the menu.", result.Value.Name.In(format.Language)]);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("{id:int}/rate")]
    [Authorize(Policy = Policies.Customer)]
    public async Task<IActionResult> Rate(int id, int stars, CancellationToken cancellationToken)
    {
        var result = await Sender.Send(new RateDishCommand(id, stars), cancellationToken);
        return ShowRating(result, id, Text["Your rating is saved."]);
    }

    [HttpPost("{id:int}/rate/remove")]
    [Authorize(Policy = Policies.Customer)]
    public async Task<IActionResult> RemoveRating(int id, CancellationToken cancellationToken)
    {
        var result = await Sender.Send(new RemoveRatingCommand(id), cancellationToken);
        return ShowRating(result, id, Text["Your rating is removed."]);
    }

    // Where people land after signing in, if their session ended while they were rating.
    [HttpGet("{id:int}/rate")]
    [HttpGet("{id:int}/rate/remove")]
    public IActionResult BackToDish(int id) => LocalRedirect($"/menu#dish-{id}");

    /// <summary>The script on the menu page gets just the new stars. Without the script, the menu opens again at that dish.</summary>
    private IActionResult ShowRating(Result<MenuItem> result, int id, string notice)
    {
        if (Refusal(result) is { } refusal) return refusal;

        var fromScript = Request.Headers.XRequestedWith == "XMLHttpRequest";
        if (fromScript) return result.IsSuccess ? PartialView("_DishRating", result.Value) : BadRequest();

        if (result.IsSuccess) Notify(notice);
        else NotifyProblem(result);
        return BackToDish(id);
    }

    private async Task<IActionResult> ShowForm(DishForm form, CancellationToken cancellationToken)
    {
        form.Courses = (await Sender.Send(new ListCoursesQuery(), cancellationToken)).Value;
        return View(form);
    }

    private async Task<IActionResult> Finish(Result<DishDto> result, DishForm form, string notice, CancellationToken cancellationToken)
    {
        if (result.IsFailure)
        {
            if (Refusal(result) is { } refusal) return refusal;
            AddErrors(result, FieldNames);
            return await ShowForm(form, cancellationToken);
        }

        Notify(Text[notice, result.Value.Name.In(format.Language)]);
        return RedirectToAction(nameof(Index));
    }
}
