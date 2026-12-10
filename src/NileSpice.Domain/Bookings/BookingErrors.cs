using NileSpice.Domain.Common;

namespace NileSpice.Domain.Bookings;

public static class BookingErrors
{
    public static readonly Error TimeUnavailable = new("booking.time.unavailable", "Time");
    public static readonly Error LengthOutOfRange = new("booking.length.out-of-range", "Length");
    public static readonly Error GuestsOutOfRange = new("booking.guests.out-of-range", "Guests");
    public static readonly Error NoteTooLong = new("booking.note.too-long", "Note");
    public static readonly Error PlaceRequired = new("booking.place.required", "Pick");
    public static readonly Error PlaceNotFound = new("booking.place.not-found", "Pick");
    public static readonly Error OneIsEnough = new("booking.place.one-is-enough", "Pick");
    public static readonly Error TooSmall = new("booking.place.too-small", "Pick");
    public static readonly Error KeptForBigger = new("booking.place.kept-for-bigger", "Pick");
    public static readonly Error NotEnoughSeats = new("booking.place.not-enough-seats", "Pick");
    public static readonly Error SpareTable = new("booking.place.spare-table", "Pick");
    public static readonly Error MixedPlaces = new("booking.place.mixed", "Pick");
    public static readonly Error Taken = Error.Conflict("booking.place.taken", "Pick");
    public static readonly Error Full = Error.Conflict("booking.full", "Pick");
    public static readonly Error Overlap = Error.Conflict("booking.overlap");
    public static readonly Error TooMany = Error.Conflict("booking.too-many");
    public static readonly Error NotFound = Error.NotFound("booking.not-found");
    public static readonly Error AlreadyCancelled = Error.Conflict("booking.cancel.already");
    public static readonly Error TooLateToCancel = Error.Conflict("booking.cancel.too-late");
    public static readonly Error WhoCancels = new("booking.cancel.who", "By");
    public static readonly Error ArrivedButCancelled = Error.Conflict("booking.arrive.cancelled");
    public static readonly Error AlreadyArrived = Error.Conflict("booking.arrive.already");
    public static readonly Error TooEarlyToArrive = Error.Conflict("booking.arrive.too-early");
    public static readonly Error NobodyCame = Error.Conflict("booking.arrive.nobody-came");
}
