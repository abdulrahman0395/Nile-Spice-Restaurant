using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Application.Menu;
using NileSpice.Application.Reviews;
using NileSpice.Domain.Common;
using NileSpice.Domain.Users;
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
    [Authorize(Policy = nameof(Permission.EditMenu))]
    public Task<IActionResult> Add(CancellationToken cancellationToken) => ShowForm(new DishForm(), cancellationToken);

    [HttpPost("add")]
    [Authorize(Policy = nameof(Permission.EditMenu))]
    public async Task<IActionResult> Add(DishForm form, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return await ShowForm(form, cancellationToken);

        var result = await Sender.Send(new AddDishCommand(form.ToDetails(), form.Upload()), cancellationToken);
        return await Finish(result, form, "{0} added to the menu.", cancellationToken);
    }

    [HttpGet("{id:int}/edit")]
    [Authorize(Policy = nameof(Permission.EditMenu))]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var dish = await Sender.Send(new GetDishQuery(id), cancellationToken);
        return dish.IsSuccess ? await ShowForm(DishForm.From(dish.Value), cancellationToken) : NotFound();
    }

    [HttpPost("{id:int}/edit")]
    [Authorize(Policy = nameof(Permission.EditMenu))]
    public async Task<IActionResult> Edit(int id, DishForm form, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return await ShowForm(form, cancellationToken);

        var result = await Sender.Send(new EditDishCommand(id, form.ToDetails(), form.Upload()), cancellationToken);
        return await Finish(result, form, "{0} saved.", cancellationToken);
    }

    [HttpPost("{id:int}/delete")]
    [Authorize(Policy = nameof(Permission.PriceMenu))]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var result = await Sender.Send(new DeleteDishCommand(id), cancellationToken);
        if (result.IsFailure) return Refusal(result) ?? BadRequest();

        Notify(Text["{0} removed from the menu.", result.Value.Name.In(format.Language)]);
        return RedirectToAction(nameof(Index));
    }

    /// <summary>The card on the menu page gets just the reviews, without the page around them.</summary>
    [HttpGet("{id:int}/reviews")]
    public async Task<IActionResult> Reviews(int id, int page, CancellationToken cancellationToken)
    {
        var size = IsFromScript ? ReviewSection.CardCount : GetReviewsQuery.FullPage;
        var found = await Sender.Send(new GetReviewsQuery(id, page, size), cancellationToken);
        if (found.IsFailure) return Refusal(found) ?? BadRequest();

        var (about, dish) = (found.Value.About, found.Value.About.Dish!);
        return IsFromScript
            ? PartialView("_Reviews", new ReviewSection(found.Value, RateBox.OnMenu(dish, about.Rating, about.Mine, format.Language), IsInCard: true))
            : View(new ReviewSection(found.Value, RateBox.OnDishPage(dish, about, format.Language)));
    }

    [HttpPost("{id:int}/rate")]
    [Authorize(Policy = Policies.Customer)]
    public async Task<IActionResult> Rate(int id, int stars, string? comment, string? returnUrl, CancellationToken cancellationToken)
    {
        var result = await Sender.Send(new RateCommand(id, stars, comment), cancellationToken);
        return ShowRating(result, id, Text["Your rating is saved."], returnUrl);
    }

    [HttpPost("{id:int}/rate/remove")]
    [Authorize(Policy = Policies.Customer)]
    public async Task<IActionResult> RemoveRating(int id, string? returnUrl, CancellationToken cancellationToken)
    {
        var result = await Sender.Send(new RemoveRatingCommand(id), cancellationToken);
        return ShowRating(result, id, Text["Your rating is removed."], returnUrl);
    }

    // Where people land after signing in, if their session ended while they were rating.
    [HttpGet("{id:int}/rate")]
    [HttpGet("{id:int}/rate/remove")]
    public IActionResult BackToDish(int id) => LocalRedirect($"/menu#dish-{id}");

    /// <summary>The script on the menu page gets just the new stars, or what is wrong. Without it, a page opens again.</summary>
    private IActionResult ShowRating(Result<Opinion> result, int id, string notice, string? returnUrl)
    {
        if (Refusal(result) is { } refusal) return refusal;

        if (IsFromScript && result.IsFailure) return BadRequest(ErrorMessage(result.Errors[0]));
        if (IsFromScript) return PartialView("_RateBox", RateBox.OnMenu(result.Value.Dish!, result.Value.Rating, result.Value.Mine, format.Language));

        if (result.IsSuccess) Notify(notice);
        else NotifyProblem(result);
        return RedirectToLocal(returnUrl, $"/menu#dish-{id}");
    }

    private bool IsFromScript => Request.Headers.XRequestedWith == "XMLHttpRequest";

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
