using Microsoft.Extensions.Localization;
using NileSpice.Application.Bookings;
using NileSpice.Domain.Bookings;

namespace NileSpice.Web.Localization;

public static class PlaceNames
{
    public static string PlaceName(this IStringLocalizer<UiText> text, ITextFormat format, PlaceDto place) =>
        place.Kind == PlaceKind.Room ? text["Family room {0}", format.Number(place.Number)] : text["Table {0}", format.Number(place.Number)];

    /// <summary>Its name and how many it seats, for people who can't see the floor plan.</summary>
    public static string PlaceLabel(this IStringLocalizer<UiText> text, ITextFormat format, PlaceDto place) =>
        text["{0}, {1}", text.PlaceName(format, place), format.Count("seat", place.Seats)];
}
