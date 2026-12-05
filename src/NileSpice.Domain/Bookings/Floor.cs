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

    /// <summary>Too few seats, and it can't be pushed together with others.</summary>
    TooSmall,

    /// <summary>Booked for some of that time.</summary>
    Taken
}

/// <summary>What one group can book for one stretch of time.</summary>
/// <param name="Combining">True when no single place is free for the whole group, so they can push tables together.</param>
/// <param name="CanBook">False when nothing free seats them all, even pushed together.</param>
public sealed record FloorChoice(int Guests, bool Combining, bool CanBook, IReadOnlyDictionary<int, PlaceState> States);

/// <summary>
/// The booking rules. A group gets a place close to its size: a bigger one opens only when every one closer to their size is taken.
/// Only when no single place is free for them can they push tables together, and then every table has to be needed.
/// </summary>
public sealed class Floor(IReadOnlyList<BookablePlace> places, IReadOnlyList<BusyPlace> busy)
{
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

        // Rooms have walls, so only tables are pushed together.
        var canBook = places.Where(p => p.Kind == PlaceKind.Table && free.Contains(p.Id)).Sum(p => p.Seats) >= guests;
        return new FloorChoice(guests, Combining: true, canBook, places.ToDictionary(p => p.Id, p =>
            !free.Contains(p.Id) ? (p.Kind == PlaceKind.Table || p.Seats >= guests ? PlaceState.Taken : PlaceState.TooSmall)
            : p.Kind == PlaceKind.Table && canBook ? PlaceState.Open
            : PlaceState.TooSmall));
    }

    /// <summary>Whether the group may book exactly these places.</summary>
    public Result Check(FloorChoice choice, IReadOnlyCollection<int> pick)
    {
        if (pick.Count == 0) return Result.Failure(BookingErrors.PlaceRequired);

        var picked = places.Where(p => pick.Contains(p.Id)).ToList();
        if (picked.Count < pick.Distinct().Count()) return Result.Failure(BookingErrors.PlaceNotFound);
        if (!choice.CanBook) return Result.Failure(BookingErrors.Full);
        if (!choice.Combining && picked.Count > 1) return Result.Failure(BookingErrors.OneIsEnough);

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
