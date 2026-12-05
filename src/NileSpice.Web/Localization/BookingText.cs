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

    public static string Length(this IStringLocalizer<UiText> text, ITextFormat format, int minutes) => minutes switch
    {
        60 => text["1 hour"],
        90 => text["1½ hours"],
        120 => text["2 hours"],
        150 => text["2½ hours"],
        180 => text["3 hours"],
        210 => text["3½ hours"],
        240 => text["4 hours"],
        _ => format.Number(minutes)
    };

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

    /// <summary>Where a booking stands, as a style name and in words. The pages, the lists and the ticket all say the same.</summary>
    public static (string Css, string Words) Status(this IStringLocalizer<UiText> text, BookingDto booking, DateTimeOffset now) =>
        booking.IsCancelled ? ("cancelled", text["Cancelled"].Value)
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
