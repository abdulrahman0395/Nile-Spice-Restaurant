using NileSpice.Domain.Common;

namespace NileSpice.Domain.Bookings;

public static class PlaceErrors
{
    public static readonly Error NumberOutOfRange = new("place.number.out-of-range", "Number");
    public static readonly Error TableSeatsOutOfRange = new("place.table-seats.out-of-range", "Seats");
    public static readonly Error RoomSeatsOutOfRange = new("place.room-seats.out-of-range", "Seats");
    public static readonly Error TableNumberTaken = Error.Conflict("place.table-number.taken", "Number");
    public static readonly Error RoomNumberTaken = Error.Conflict("place.room-number.taken", "Number");
    public static readonly Error NotFound = Error.NotFound("place.not-found");
    public static readonly Error HasBookings = Error.Conflict("place.has-bookings");
    public static readonly Error SeatsHaveBookings = Error.Conflict("place.seats.has-bookings", "Seats");
}
