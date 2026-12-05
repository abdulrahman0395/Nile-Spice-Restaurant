using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using NileSpice.Application.Bookings;
using NileSpice.Domain.Bookings;

namespace NileSpice.Web.Models;

public sealed class PlaceForm
{
    [Required(ErrorMessage = "Enter a number")]
    public int? Number { get; set; }

    public int Seats { get; set; }

    /// <summary>The choices of seats, which depend on whether it's a table or a room.</summary>
    [BindNever]
    public (int Min, int Max) SeatChoices { get; set; }

    public static PlaceForm From(PlaceDto place) => new PlaceForm { Number = place.Number, Seats = place.Seats }.For(place);

    public PlaceForm For(PlaceDto place)
    {
        SeatChoices = Place.SeatsFor(place.Kind);
        return this;
    }
}

/// <summary>Where a dragged place was dropped, or which way an arrow button moves it.</summary>
public sealed class MovePlaceForm
{
    public const int StepSize = 20;

    public int? X { get; set; }

    public int? Y { get; set; }

    public string? Step { get; set; }

    public (int X, int Y)? Target(PlaceDto place) => Step switch
    {
        "up" => (place.X, place.Y - StepSize),
        "down" => (place.X, place.Y + StepSize),
        "left" => (place.X - StepSize, place.Y),
        "right" => (place.X + StepSize, place.Y),
        null when X is { } x && Y is { } y => (x, y),
        _ => null
    };
}

/// <param name="Chosen">The place being changed, if any.</param>
public sealed record TablesPage(IReadOnlyList<PlaceDto> Places, PlaceDto? Chosen, PlaceForm Form)
{
    public static readonly PlaceKind[] Kinds = [PlaceKind.Table, PlaceKind.Room];
}
