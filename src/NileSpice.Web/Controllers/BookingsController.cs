using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Application.Accounts;
using NileSpice.Application.Bookings;
using NileSpice.Domain.Bookings;
using NileSpice.Domain.Users;
using NileSpice.Web.Identity;
using NileSpice.Web.Localization;
using NileSpice.Web.Models;
using NileSpice.Web.Tickets;

namespace NileSpice.Web.Controllers;

/// <summary>Bookings once they're made: the staff's list for a day, a customer's own, and each one on its own page.</summary>
[Route("bookings")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class BookingsController(
    ISender sender, IStringLocalizer<UiText> text, IStringLocalizer<ErrorText> errors, TimeProvider clock, TicketPdf tickets, IOptions<SiteOptions> site)
    : AppController(sender, text, errors)
{
    [HttpGet("")]
    [Authorize(Policy = nameof(Permission.SeeBookings))]
    public async Task<IActionResult> Day(DateOnly? day, CancellationToken cancellationToken)
    {
        var result = await Sender.Send(new ListDayBookingsQuery(day), cancellationToken);
        return result.IsSuccess ? View(new DayBookingsPage(result.Value, clock.GetUtcNow())) : Forbid();
    }

    [HttpGet("/account/bookings")]
    [Authorize(Policy = Policies.Customer)]
    public async Task<IActionResult> Mine(CancellationToken cancellationToken)
    {
        var result = await Sender.Send(new ListMyBookingsQuery(), cancellationToken);
        return result.IsSuccess ? View(new MyBookingsPage(result.Value, clock.GetUtcNow())) : Forbid();
    }

    [HttpGet("{code}")]
    [Authorize]
    public async Task<IActionResult> Show(string code, CancellationToken cancellationToken)
    {
        var result = await Sender.Send(new GetBookingQuery(code.ToUpperInvariant()), cancellationToken);
        if (result.IsFailure) return NotFound();

        var booking = result.Value;
        var page = new BookingPage(booking, clock.GetUtcNow(), Link(booking.Code));
        if (TempData[BookController.JustBooked] as string != booking.Code) return View(page);

        // Right after booking, the guest hears the email is coming, with a button to their inbox when we know where it is.
        var me = await Sender.Send(new GetProfileQuery(), cancellationToken);
        return View(me.IsSuccess && me.Value.User.Id == booking.CustomerId ? page with { JustBooked = true, Inbox = Inboxes.For(me.Value.User.Email) } : page);
    }

    [HttpGet("{code}/ticket")]
    [Authorize]
    public async Task<IActionResult> Ticket(string code, CancellationToken cancellationToken)
    {
        var result = await Sender.Send(new GetBookingQuery(code.ToUpperInvariant()), cancellationToken);
        if (result.IsFailure) return NotFound();

        var booking = result.Value;
        return File(tickets.Make(booking, Link(booking.Code), clock.GetUtcNow()), "application/pdf", $"ticket-{booking.Code}.pdf");
    }

    /// <summary>The staff let the guests in, usually after scanning their ticket.</summary>
    [HttpPost("{code}/arrived")]
    [Authorize(Policy = nameof(Permission.MarkArrived))]
    public async Task<IActionResult> Arrived(string code, string? returnUrl, CancellationToken cancellationToken)
    {
        var result = await Sender.Send(new MarkArrivedCommand(code.ToUpperInvariant()), cancellationToken);
        if (Refusal(result) is { } refusal) return refusal;

        if (result.IsSuccess) Notify(Text["Booking {0}: the guests are in.", result.Value.Code]);
        else NotifyProblem(result);
        return RedirectToLocal(returnUrl, $"/bookings/{code.ToUpperInvariant()}");
    }

    [HttpPost("{code}/cancel")]
    [Authorize]
    public async Task<IActionResult> Cancel(string code, CancelledBy? by, string? returnUrl, CancellationToken cancellationToken)
    {
        var result = await Sender.Send(new CancelBookingCommand(code.ToUpperInvariant(), by), cancellationToken);
        if (Refusal(result) is { } refusal) return refusal;

        if (result.IsSuccess) Notify(Text["Booking {0} cancelled.", result.Value.Code]);
        else NotifyProblem(result);
        return RedirectToLocal(returnUrl, $"/bookings/{code.ToUpperInvariant()}");
    }

    private string Link(string code) => BookingQr.Link(site.Value.PublicUrl, code);
}
