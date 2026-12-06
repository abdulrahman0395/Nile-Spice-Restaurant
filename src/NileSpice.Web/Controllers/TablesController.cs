using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Application.Bookings;
using NileSpice.Domain.Bookings;
using NileSpice.Domain.Users;
using NileSpice.Web.Identity;
using NileSpice.Web.Localization;
using NileSpice.Web.Models;

namespace NileSpice.Web.Controllers;

/// <summary>Where admins lay out the tables and family rooms guests can book.</summary>
[Route("site/tables")]
[Authorize(Policy = nameof(Permission.EditTables))]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class TablesController(
    ISender sender, IStringLocalizer<UiText> text, IStringLocalizer<ErrorText> errors, ITextFormat format)
    : AppController(sender, text, errors)
{
    private const string Panel = "change";

    [HttpGet("")]
    public async Task<IActionResult> Index(int? place, CancellationToken cancellationToken)
    {
        var places = await ListAsync(cancellationToken);
        var chosen = places.FirstOrDefault(p => p.Id == place);
        return View(new TablesPage(places, chosen, chosen is null ? new PlaceForm() : PlaceForm.From(chosen)));
    }

    [HttpPost("add")]
    public async Task<IActionResult> Add(PlaceKind kind, int seats, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return BadRequest();

        var result = await Sender.Send(new AddPlaceCommand(kind, seats), cancellationToken);
        if (Refusal(result) is { } refusal) return refusal;
        if (result.IsFailure)
        {
            NotifyProblem(result);
            return RedirectToAction(nameof(Index));
        }

        var (place, crowded) = result.Value;
        var name = Text.PlaceName(format, place);
        Notify(crowded ? Text["{0} added. There was no empty space, so drag it where it goes.", name] : Text["{0} added.", name]);
        return RedirectToAction(nameof(Index), null, new { place = place.Id }, Panel);
    }

    [HttpPost("{id:int}/edit")]
    public async Task<IActionResult> Edit(int id, PlaceForm form, CancellationToken cancellationToken)
    {
        if (ModelState.IsValid)
        {
            var result = await Sender.Send(new EditPlaceCommand(id, form.Number!.Value, form.Seats), cancellationToken);
            if (result.IsSuccess)
            {
                Notify(Text["{0} saved.", Text.PlaceName(format, result.Value)]);
                return RedirectToAction(nameof(Index), null, new { place = id }, Panel);
            }

            if (Refusal(result) is { } refusal) return refusal;
            AddErrors(result);
        }

        var places = await ListAsync(cancellationToken);
        var chosen = places.FirstOrDefault(p => p.Id == id);
        return chosen is null ? NotFound() : View(nameof(Index), new TablesPage(places, chosen, form.For(chosen)));
    }

    [HttpPost("{id:int}/move")]
    public async Task<IActionResult> Move(int id, MovePlaceForm form, CancellationToken cancellationToken)
    {
        var place = (await ListAsync(cancellationToken)).FirstOrDefault(p => p.Id == id);
        if (place is null) return NotFound();
        if (form.Target(place) is not { } to) return BadRequest();

        var result = await Sender.Send(new MovePlaceCommand(id, to.X, to.Y), cancellationToken);
        if (result.IsFailure) return Refusal(result) ?? BadRequest();

        // The script puts the place where the server kept it, in case the walls stopped it.
        return Request.Headers.XRequestedWith == "XMLHttpRequest"
            ? Json(new { x = result.Value.X, y = result.Value.Y })
            : RedirectToAction(nameof(Index), null, new { place = id }, Panel);
    }

    [HttpPost("{id:int}/remove")]
    public async Task<IActionResult> Remove(int id, CancellationToken cancellationToken)
    {
        var result = await Sender.Send(new RemovePlaceCommand(id), cancellationToken);
        if (Refusal(result) is { } refusal) return refusal;

        if (result.IsSuccess) Notify(Text["{0} removed.", Text.PlaceName(format, result.Value)]);
        else NotifyProblem(result);
        return RedirectToAction(nameof(Index));
    }

    private async Task<IReadOnlyList<PlaceDto>> ListAsync(CancellationToken cancellationToken) =>
        (await Sender.Send(new ListPlacesQuery(), cancellationToken)).Value;
}
