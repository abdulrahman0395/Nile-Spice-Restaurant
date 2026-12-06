using NileSpice.Domain.Common;

namespace NileSpice.Domain.Bookings;

/// <summary>A table or family room, the way the booking rules see it.</summary>
public sealed record BookablePlace(int Id, PlaceKind Kind, int Seats);

/// <summary>A place someone booked, and for when.</summary>
public sealed record BusyPlace(int PlaceId, DateTimeOffset From, DateTimeOffset To);

public enum PlaceState
{
    /// <summary>Free, and as close to the group's size as anything free.</summary>
    Open,

    /// <summary>Free, but bigger than another free one, so it's kept for bigger groups.</summary>
    KeptForBigger,

    /// <summary>Too few seats, and not enough of its kind is free to make up the rest.</summary>
    TooSmall,

    /// <summary>Booked for some of that time.</summary>
    Taken
}

/// <summary>What one group can book for one stretch of time.</summary>
/// <param name="Combining">True when no single place is free for the whole group, so they take several tables or several family rooms.</param>
/// <param name="CanBook">False when nothing free seats them all, even several together.</param>
public sealed record FloorChoice(int Guests, bool Combining, bool CanBook, IReadOnlyDictionary<int, PlaceState> States);

/// <summary>
/// The booking rules. A group gets a place close to its size: a bigger one opens only when every one closer to their size is taken.
/// Only when no single place is free for them can they take several: tables pushed together, or family rooms. Never tables
/// with rooms, and every place has to be needed.
/// </summary>
public sealed class Floor(IReadOnlyList<BookablePlace> places, IReadOnlyList<BusyPlace> busy)
{
    /// <summary>
    /// The biggest group the site books: as many as every family room together seats, or every table if there are no rooms.
    /// Bigger groups call the restaurant.
    /// </summary>
    public static int MaxGuests(IReadOnlyCollection<BookablePlace> places)
    {
        var rooms = places.Where(p => p.Kind == PlaceKind.Room).Sum(p => p.Seats);
        var together = rooms > 0 ? rooms : places.Sum(p => p.Seats);

        // A table can seat more than a small room, and a group that fits it can still book it.
        return Math.Max(together, places.Select(p => p.Seats).DefaultIfEmpty(Booking.MinGuests).Max());
    }

    public bool IsFree(int placeId, DateTimeOffset from, DateTimeOffset to) =>
        !busy.Any(b => b.PlaceId == placeId && b.From < to && from < b.To);

    public FloorChoice For(int guests, DateTimeOffset from, DateTimeOffset to)
    {
        var free = places.Where(p => IsFree(p.Id, from, to)).Select(p => p.Id).ToHashSet();
        var fitting = places.Where(p => free.Contains(p.Id) && p.Seats >= guests).ToList();
        if (fitting.Count > 0)
        {
            var closest = fitting.Min(p => p.Seats);
            return new FloorChoice(guests, Combining: false, CanBook: true, places.ToDictionary(p => p.Id, p =>
                p.Seats < guests ? PlaceState.TooSmall
                : !free.Contains(p.Id) ? PlaceState.Taken
                : p.Seats == closest ? PlaceState.Open
                : PlaceState.KeptForBigger));
        }

        // Tables are pushed together and a family can spread over several rooms, but a room and a table are apart.
        var enough = places.Where(p => free.Contains(p.Id)).GroupBy(p => p.Kind)
            .Where(kind => kind.Sum(p => p.Seats) >= guests).Select(kind => kind.Key).ToHashSet();
        return new FloorChoice(guests, Combining: true, CanBook: enough.Count > 0, places.ToDictionary(p => p.Id, p =>
            !free.Contains(p.Id) ? PlaceState.Taken
            : enough.Contains(p.Kind) ? PlaceState.Open
            : PlaceState.TooSmall));
    }

    /// <summary>Whether the group may book exactly these places.</summary>
    public Result Check(FloorChoice choice, IReadOnlyCollection<int> pick)
    {
        if (choice.Guests > MaxGuests(places)) return Result.Failure(BookingErrors.GuestsOutOfRange);
        if (pick.Count == 0) return Result.Failure(BookingErrors.PlaceRequired);

        var picked = places.Where(p => pick.Contains(p.Id)).ToList();
        if (picked.Count < pick.Distinct().Count()) return Result.Failure(BookingErrors.PlaceNotFound);
        if (!choice.CanBook) return Result.Failure(BookingErrors.Full);
        if (!choice.Combining && picked.Count > 1) return Result.Failure(BookingErrors.OneIsEnough);
        if (picked.Select(p => p.Kind).Distinct().Count() > 1) return Result.Failure(BookingErrors.MixedPlaces);

        foreach (var place in picked)
        {
            var problem = choice.States[place.Id] switch
            {
                PlaceState.Taken => BookingErrors.Taken,
                PlaceState.KeptForBigger => BookingErrors.KeptForBigger,
                PlaceState.TooSmall => BookingErrors.TooSmall,
                _ => null
            };
            if (problem is not null) return Result.Failure(problem);
        }

        if (!choice.Combining) return Result.Success();

        var seats = picked.Sum(p => p.Seats);
        if (seats < choice.Guests) return Result.Failure(BookingErrors.NotEnoughSeats);
        return seats - picked.Min(p => p.Seats) >= choice.Guests ? Result.Failure(BookingErrors.SpareTable) : Result.Success();
    }
}
