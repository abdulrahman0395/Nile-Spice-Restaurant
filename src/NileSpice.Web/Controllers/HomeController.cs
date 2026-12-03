using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using NileSpice.Application.Abstractions;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Application.Menu;
using NileSpice.Application.Reviews;
using NileSpice.Web.Localization;
using NileSpice.Web.Models;

namespace NileSpice.Web.Controllers;

public sealed class HomeController(ISender sender, IStringLocalizer<UiText> text, IStringLocalizer<ErrorText> errors, ISiteContent site, PhotoCredits credits)
    : AppController(sender, text, errors)
{
    [HttpGet("/")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var guests = await Sender.Send(new GetReviewsQuery(DishId: null, PageSize: HomePage.CommentCount, OnlyWithComment: true), cancellationToken);
        if (!site.Current.Dishes.IsShown) return View(new HomePage([], guests.Value));

        var top = await Sender.Send(new GetTopDishesQuery(site.Current.Dishes.Count), cancellationToken);
        return View(new HomePage(top.Value, guests.Value));
    }

    [HttpGet("/credits")]
    public IActionResult Credits() => credits.Current is { Length: > 0 } text ? View(model: text) : NotFound();
}
