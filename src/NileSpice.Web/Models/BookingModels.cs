using System.Globalization;
using NileSpice.Application.Bookings;

namespace NileSpice.Web.Models;

/// <summary>What a customer chose on the booking page so far. It all comes from the page address, so every choice is a link.</summary>
public sealed class BookQuery
{
    public DateOnly? Day { get; set; }

    /// <summary>Minutes from midnight of the day. Past 1440 is after midnight.</summary>
    public int? Time { get; set; }

    public int? Length { get; set; }

    /// <summary>As typed in the box, so the digits on the Arabic pages count too. <see cref="GuestCount"/> is the number.</summary>
    public string? Guests { get; set; }

    public List<int> Pick { get; set; } = [];

    /// <summary>Null when <see cref="Guests"/> isn't a number. Too many digits is as many as can be.</summary>
    public int? GuestCount
    {
        get
        {
            var digits = string.Concat((Guests ?? "").Trim().Select(c => char.IsDigit(c) ? (char)('0' + (int)char.GetNumericValue(c)) : c));
            if (digits.Length == 0 || !digits.All(char.IsAsciiDigit)) return null;
            return int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var count) ? count : int.MaxValue;
        }
    }
}

public sealed class BookForm
{
    public DateOnly Day { get; set; }

    public int Time { get; set; }

    public int Length { get; set; }

    public int Guests { get; set; }

    public List<int> Pick { get; set; } = [];

    public string? Note { get; set; }
}

/// <param name="Today">The date in Cairo, to call it "Today".</param>
/// <param name="Note">What the customer typed before a booking failed, so it isn't lost.</param>
/// <param name="Problem">Why the booking failed.</param>
public sealed record BookPage(BookingFloor Floor, DateOnly Today, string? Note = null, string? Problem = null)
{
    public IReadOnlyList<PlaceDto> Picked => [.. Floor.Places.Where(p => Floor.Pick.Contains(p.Place.Id)).Select(p => p.Place)];

    /// <summary>This page with some choices changed. The rest stay as they are.</summary>
    public string Link(
        DateOnly? day = null, int? time = null, int? length = null, int? guests = null, IEnumerable<int>? pick = null, string part = "when")
    {
        List<string> query = [];
        if ((day ?? Floor.Day) is { } d) query.Add($"day={d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}");
        if ((time ?? Floor.Time) is { } t) query.Add($"time={t}");
        query.Add($"length={length ?? Floor.Length}");
        query.Add($"guests={guests ?? Floor.Guests}");
        query.AddRange((pick ?? Floor.Pick).Select(id => $"pick={id}"));
        return $"/book?{string.Join('&', query)}#{part}";
    }

    /// <summary>Picks or unpicks a place. Only tables pushed together, or family rooms together, are picked several at a time.</summary>
    public string Toggle(int placeId)
    {
        var pick = Floor.Pick.Contains(placeId) ? Floor.Pick.Where(id => id != placeId)
            : Floor.Combining ? Floor.Pick.Append(placeId)
            : [placeId];
        return Link(pick: [.. pick], part: "ticket");
    }
}

/// <param name="Link">The address the code on the ticket opens.</param>
/// <param name="JustBooked">The customer has just booked it, so the page says the email is on its way.</param>
/// <param name="Inbox">Where to read that email, when the address belongs to a mail service the site knows.</param>
public sealed record BookingPage(BookingDto Booking, DateTimeOffset Now, string Link, bool JustBooked = false, Inbox? Inbox = null);

public sealed record MyBookingsPage(IReadOnlyList<BookingDto> Bookings, DateTimeOffset Now)
{
    public IReadOnlyList<BookingDto> Upcoming => [.. Bookings.Where(b => !b.IsCancelled && b.EndsAt > Now).OrderBy(b => b.StartsAt)];

    public IReadOnlyList<BookingDto> Earlier => [.. Bookings.Where(b => b.IsCancelled || b.EndsAt <= Now)];
}

public sealed record DayBookingsPage(DayBookings Day, DateTimeOffset Now)
{
    public int Guests => Day.Bookings.Where(b => !b.IsCancelled).Sum(b => b.Guests);
}

/// <param name="ForStaff">The staff see who booked it. Customers see the date, since their list spans many days.</param>
/// <param name="ReturnUrl">Where cancelling comes back to. Only a booking in a list has one.</param>
public sealed record CancelForm(BookingDto Booking, string? ReturnUrl);

/// <param name="ReturnUrl">Where cancelling it comes back to.</param>
public sealed record BookingItem(BookingDto Booking, DateTimeOffset Now, bool ForStaff, string ReturnUrl);
