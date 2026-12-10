using Microsoft.Extensions.Localization;
using NileSpice.Application.Bookings;
using NileSpice.Domain.Bookings;
using NileSpice.Domain.Restaurant;

namespace NileSpice.Web.Localization;

/// <summary>Bookings in words, in the visitor's language. Times are shown on Cairo clocks.</summary>
public static class BookingText
{
    /// <summary>Minutes from midnight on a Cairo clock.</summary>
    public static int TimeOfDay(DateTimeOffset moment)
    {
        var local = CairoTime.From(moment);
        return local.Hour * 60 + local.Minute;
    }

    /// <summary>A stay in whole hours, or with a half: "2 hours", "2½ hours".</summary>
    public static string Length(this ITextFormat format, int minutes) =>
        format.Count(minutes % 60 == 0 ? "hour" : "hours-and-a-half", minutes / 60);

    /// <summary>What happens when nobody comes, with the times of this booking. Times are minutes from midnight.</summary>
    public static string LateRule(this IStringLocalizer<UiText> text, ITextFormat format, int noShowAt, int endsAt) =>
        text["If nobody has come by {0}, half an hour after the start, the booking is cancelled by itself. Coming late doesn't make it longer: it still ends at {1}.",
            format.Time(noShowAt), format.Time(endsAt)];

    public static string LateRule(this IStringLocalizer<UiText> text, ITextFormat format, BookingDto booking) =>
        text.LateRule(format, TimeOfDay(booking.NoShowAt), TimeOfDay(booking.EndsAt));

    /// <summary>"Today", "Tomorrow", or the day of the week.</summary>
    public static string DayLabel(this IStringLocalizer<UiText> text, ITextFormat format, DateOnly day, DateOnly today) =>
        day == today ? text["Today"] : day == today.AddDays(1) ? text["Tomorrow"] : format.Day(day.DayOfWeek);

    /// <summary>The day of the week and the date.</summary>
    public static string LongDate(this IStringLocalizer<UiText> text, ITextFormat format, DateOnly day) =>
        text["{0}, {1}", format.Day(day.DayOfWeek), format.Date(day)];

    /// <summary>The date on a Cairo calendar, so a booking just after midnight shows the day it really is.</summary>
    public static string DateOf(this IStringLocalizer<UiText> text, ITextFormat format, DateTimeOffset moment) =>
        text.LongDate(format, CairoTime.DateOf(moment));

    public static string Span(this IStringLocalizer<UiText> text, ITextFormat format, BookingDto booking) =>
        text["{0} to {1}", format.Time(TimeOfDay(booking.StartsAt)), format.Time(TimeOfDay(booking.EndsAt))];

    public static string PlaceNames(this IStringLocalizer<UiText> text, ITextFormat format, IEnumerable<PlaceDto> places) =>
        string.Join(" + ", places.Select(p => text.PlaceName(format, p)));

    /// <summary>The booking's details as the ticket and the emails list them.</summary>
    /// <returns>Typed values are the customer's own words, in whatever language they wrote them.</returns>
    public static IEnumerable<(string Label, string Value, bool Typed)> Facts(this IStringLocalizer<UiText> text, ITextFormat format, BookingDto booking)
    {
        yield return (text["Day"].Value, text.DateOf(format, booking.StartsAt), false);
        yield return (text["Time"].Value, text.Span(format, booking), false);
        yield return (text["Stay"].Value, format.Length(booking.Minutes), false);
        yield return (text["Guests"].Value, format.Count("person", booking.Guests), false);
        yield return (text["Name"].Value, booking.CustomerName, true);
        if (booking.Note is { } note) yield return (text["Note"].Value, note, true);
    }

    /// <summary>Where a booking stands, as a style name and in words. The pages, the lists and the ticket all say the same.</summary>
    public static (string Css, string Words) Status(this IStringLocalizer<UiText> text, BookingDto booking, DateTimeOffset now) =>
        booking.NobodyCame ? ("cancelled", text["Nobody came"].Value)
        : booking.IsCancelled ? ("cancelled", text["Cancelled"].Value)
        : booking.HasArrived ? ("arrived", text["Arrived"].Value)
        : now >= booking.EndsAt ? ("over", text["Over"].Value)
        : now >= booking.StartsAt ? ("now", text["Going on now"].Value)
        : ("ahead", text["Coming up"].Value);

    /// <summary>What a place on the booking floor is to this group, for people who can't see the colours.</summary>
    public static string State(this IStringLocalizer<UiText> text, ITextFormat format, PlaceOption option, bool picked, int guests) => option.State switch
    {
        _ when picked => text["picked"],
        PlaceState.Open => text["free for you"],
        PlaceState.KeptForBigger => text["kept for a bigger group"],
        PlaceState.TooSmall => text["not enough seats for {0}", format.Count("person", guests)],
        _ when option.FreeAt is { } at => text["booked, free from {0}", format.Time(at)],
        _ => text["booked, and not free later that day"]
    };
}
