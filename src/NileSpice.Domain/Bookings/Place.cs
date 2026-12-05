using NileSpice.Domain.Common;

namespace NileSpice.Domain.Bookings;

/// <summary>
/// A table, or a family room with its own door, that guests can book. Admins lay them out on the
/// <see cref="FloorPlan"/>. A removed place stays in the database, so past bookings can still name it.
/// </summary>
public sealed class Place
{
    public const int MaxNumber = 99;
    public const int MinTableSeats = 2;
    public const int MaxTableSeats = 10;
    public const int MinRoomSeats = 4;
    public const int MaxRoomSeats = 20;

    // For EF Core.
    private Place()
    {
    }

    public int Id { get; private set; }

    public PlaceKind Kind { get; private set; }

    /// <summary>What guests and staff call it. A table and a room may share a number; two tables may not.</summary>
    public int Number { get; private set; }

    public int Seats { get; private set; }

    /// <summary>Where its middle is on the floor plan.</summary>
    public int X { get; private set; }

    public int Y { get; private set; }

    public DateTimeOffset? RemovedAt { get; private set; }

    public PlaceShape Shape => PlaceShape.Of(Kind, Seats);

    public static (int Min, int Max) SeatsFor(PlaceKind kind) =>
        kind == PlaceKind.Room ? (MinRoomSeats, MaxRoomSeats) : (MinTableSeats, MaxTableSeats);

    public static Result<Place> Create(PlaceKind kind, int number, int seats, int x, int y)
    {
        var place = new Place { Kind = kind };
        var result = place.Change(number, seats);
        if (result.IsFailure) return Result<Place>.Failure(result.Errors);

        place.MoveTo(x, y);
        return place;
    }

    /// <summary>A place that grows is moved in from the walls, if it has to be.</summary>
    public Result Change(int number, int seats)
    {
        var errors = new List<Error>();
        if (number is < 1 or > MaxNumber) errors.Add(PlaceErrors.NumberOutOfRange);
        var (min, max) = SeatsFor(Kind);
        if (seats < min || seats > max) errors.Add(Kind == PlaceKind.Room ? PlaceErrors.RoomSeatsOutOfRange : PlaceErrors.TableSeatsOutOfRange);
        if (errors.Count > 0) return Result.Failure(errors);

        Number = number;
        Seats = seats;
        MoveTo(X, Y);
        return Result.Success();
    }

    public void MoveTo(int x, int y) => (X, Y) = FloorPlan.Keep(Shape, x, y);

    public void Remove(DateTimeOffset at) => RemovedAt ??= at;

    /// <summary>True when another place of the same kind already has <paramref name="number"/>.</summary>
    public static bool NumberTaken(IEnumerable<Place> places, PlaceKind kind, int number, Place? except = null) =>
        places.Any(p => p != except && p.Kind == kind && p.Number == number);
}
