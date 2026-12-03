using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Application.Reviews;
using NileSpice.Domain.Common;
using NileSpice.Web.Identity;
using NileSpice.Web.Localization;
using NileSpice.Web.Models;

namespace NileSpice.Web.Controllers;

/// <summary>What customers say about the restaurant. Reviews of a dish are with the menu.</summary>
[Route("reviews")]
public sealed class ReviewsController(ISender sender, IStringLocalizer<UiText> text, IStringLocalizer<ErrorText> errors)
    : AppController(sender, text, errors)
{
    [HttpGet("")]
    public async Task<IActionResult> Index(int page, CancellationToken cancellationToken)
    {
        var reviews = (await Sender.Send(new GetReviewsQuery(DishId: null, page), cancellationToken)).Value;
        return View(new ReviewSection(reviews, RateBox.OnReviewsPage(reviews.About, Text["Nile & Spice"])));
    }

    [HttpPost("rate")]
    [Authorize(Policy = Policies.Customer)]
    public async Task<IActionResult> Rate(int stars, string? comment, CancellationToken cancellationToken) =>
        Finish(await Sender.Send(new RateCommand(DishId: null, stars, comment), cancellationToken), Text["Your rating is saved."]);

    [HttpPost("rate/remove")]
    [Authorize(Policy = Policies.Customer)]
    public async Task<IActionResult> RemoveRating(CancellationToken cancellationToken) =>
        Finish(await Sender.Send(new RemoveRatingCommand(DishId: null), cancellationToken), Text["Your rating is removed."]);

    // Where people land after signing in, if their session ended while they were rating.
    [HttpGet("rate")]
    [HttpGet("rate/remove")]
    public IActionResult BackToReviews() => LocalRedirect(RateBox.Restaurant);

    private IActionResult Finish(Result<Opinion> result, string notice)
    {
        if (Refusal(result) is { } refusal) return refusal;

        if (result.IsSuccess) Notify(notice);
        else NotifyProblem(result);
        return BackToReviews();
    }
}
