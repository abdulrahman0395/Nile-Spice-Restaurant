using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Application.Bookings;
using NileSpice.Domain.Restaurant;
using NileSpice.Web.Identity;
using NileSpice.Web.Localization;
using NileSpice.Web.Models;

namespace NileSpice.Web.Controllers;

/// <summary>Where guests pick a time and a table on the floor plan. Anyone can look; customers book.</summary>
[Route("book")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class BookController(
    ISender sender, IStringLocalizer<UiText> text, IStringLocalizer<ErrorText> errors, ITextFormat format, TimeProvider clock)
    : AppController(sender, text, errors)
{
    /// <summary>Kept for the next page only, so the booking page says the email is coming just once.</summary>
    public const string JustBooked = "JustBooked";

    [HttpGet("")]
    public Task<IActionResult> Index(BookQuery query, CancellationToken cancellationToken) =>
        ShowAsync(query.Day, query.Time, query.Length, query.GuestCount, query.Pick, null, null, cancellationToken);

    [HttpPost("")]
    [Authorize(Policy = Policies.Customer)]
    public async Task<IActionResult> Book(BookForm form, CancellationToken cancellationToken)
    {
        var result = await Sender.Send(new BookTableCommand(form.Day, form.Time, form.Length, form.Guests, form.Pick, form.Note, format.Language), cancellationToken);
        if (result.IsSuccess)
        {
            var booking = result.Value;
            Notify(Text["Booked. {0} is yours on {1}, {2}.", Text.PlaceNames(format, booking.Places), Text.DateOf(format, booking.StartsAt), Text.Span(format, booking)]);
            TempData[JustBooked] = booking.Code;
            // Written out, since the site makes the addresses it builds lowercase and the number is printed in capitals.
            return Redirect($"/bookings/{booking.Code}");
        }

        if (Refusal(result) is { } refusal) return refusal;
        return await ShowAsync(form.Day, form.Time, form.Length, form.Guests, form.Pick, form.Note, ErrorMessage(result.Errors[0]), cancellationToken);
    }

    private async Task<IActionResult> ShowAsync(
        DateOnly? day, int? time, int? length, int? guests, IReadOnlyList<int> pick, string? note, string? problem, CancellationToken cancellationToken)
    {
        var floor = await Sender.Send(new GetBookingFloorQuery(day, time, length, guests, pick), cancellationToken);
        var page = new BookPage(floor.Value, CairoTime.DateOf(clock.GetUtcNow()), note, problem);

        // The script asks for the part that changes, so the note being typed and the scroll position stay.
        return Request.Headers.XRequestedWith == "XMLHttpRequest" ? PartialView("_BookingFloor", page) : View(nameof(Index), page);
    }
}
