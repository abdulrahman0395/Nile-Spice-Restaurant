using System.Security.Cryptography;
using NileSpice.Domain.Common;

namespace NileSpice.Domain.Bookings;

/// <summary>
/// A customer's table, family room, tables pushed together or family rooms together, from one time to another. Cancelling
/// keeps it, so the restaurant can see what happened, and so does nobody coming. It goes when the customer's account is deleted.
/// </summary>
public sealed class Booking
{
    public const int CodeLength = 8;
    public const int MinGuests = 1;
    public const int MaxNoteLength = 300;

    /// <summary>How many bookings a customer can have coming up at once.</summary>
    public const int MaxUpcoming = 3;

    /// <summary>Guests who come early can be let in from this many minutes before their time.</summary>
    public const int EarlyArrival = 60;

    /// <summary>
    /// If nobody has come this many minutes after the start, the booking cancels itself and its places are free again. Guests
    /// who come late still leave at the time they booked until.
    /// </summary>
    public const int NoShowAfter = 30;

    // No 0, O, 1 or I, so a code read out on the phone can't be mistaken.
    private const string CodeLetters = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    private readonly List<BookedPlace> _places = [];
    private readonly List<BookingEmail> _emails = [];

    // For EF Core.
    private Booking()
    {
    }

    public int Id { get; private set; }

    /// <summary>Short and hard to guess. The customer shows it at the door.</summary>
    public string Code { get; private set; } = "";

    public Guid UserId { get; private set; }

    public DateTimeOffset StartsAt { get; private set; }

    public DateTimeOffset EndsAt { get; private set; }

    public int Guests { get; private set; }

    public string? Note { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? CancelledAt { get; private set; }

    /// <summary>When the staff let the guests in.</summary>
    public DateTimeOffset? ArrivedAt { get; private set; }

    /// <summary>When the booking cancels itself if nobody has come.</summary>
    public DateTimeOffset NoShowAt => StartsAt.AddMinutes(NoShowAfter);

    public IReadOnlyList<BookedPlace> Places => _places;

    /// <summary>The language the guest booked in. Their emails are written in it.</summary>
    public Language Language { get; private set; }

    public IReadOnlyList<BookingEmail> Emails => _emails;

    public static string NewCode() => RandomNumberGenerator.GetString(CodeLetters, CodeLength);

    /// <summary>Nobody came by <see cref="NoShowAt"/>. Nothing is saved then: the booking counts as cancelled from that moment.</summary>
    public bool NobodyCame(DateTimeOffset now) => CancelledAt is null && ArrivedAt is null && now >= NoShowAt;

    /// <summary>
    /// The guests and the note. How many the site books, and whether the places and the time are free, is the
    /// <see cref="Floor"/>'s call.
    /// </summary>
    public static Result Check(int guests, string? note)
    {
        List<Error> errors = [];
        if (guests < MinGuests) errors.Add(BookingErrors.GuestsOutOfRange);
        if (FreeText.Clean(note)?.Length > MaxNoteLength) errors.Add(BookingErrors.NoteTooLong);
        return errors.Count > 0 ? Result.Failure(errors) : Result.Success();
    }

    /// <summary>A customer can't be in two places at once, and can hold only a few bookings ahead.</summary>
    /// <param name="upcoming">The customer's bookings that aren't cancelled and haven't ended.</param>
    public static Result CheckCustomer(IReadOnlyCollection<Booking> upcoming, DateTimeOffset from, DateTimeOffset to)
    {
        if (upcoming.Any(b => b.StartsAt < to && from < b.EndsAt)) return Result.Failure(BookingErrors.Overlap);
        return upcoming.Count >= MaxUpcoming ? Result.Failure(BookingErrors.TooMany) : Result.Success();
    }

    public static Result<Booking> Create(
        string code, Guid userId, DateTimeOffset startsAt, DateTimeOffset endsAt, int guests, string? note, IEnumerable<int> placeIds,
        DateTimeOffset now, Language language = Language.English)
    {
        var check = Check(guests, note);
        if (check.IsFailure) return Result<Booking>.Failure(check.Errors);

        var booking = new Booking
        {
            Code = code, UserId = userId, StartsAt = startsAt, EndsAt = endsAt, Guests = guests, Note = FreeText.Clean(note), CreatedAt = now,
            Language = language
        };
        booking._places.AddRange(placeIds.Distinct().Select(id => new BookedPlace(id)));
        booking.Owe(BookingEmailKind.Confirmation, now);
        var reminder = startsAt.AddMinutes(-BookingEmail.ReminderBefore);
        if (reminder > now) booking.Owe(BookingEmailKind.Reminder, reminder);
        booking.Owe(BookingEmailKind.NobodyCame, booking.NoShowAt);
        return booking;
    }

    /// <summary>
    /// Customers can cancel until it starts. Staff can until it cancels itself, for guests who call to say they can't come.
    /// The guest gets an email saying who wanted it cancelled.
    /// </summary>
    public Result Cancel(DateTimeOffset at, bool byStaff, CancelledBy by = CancelledBy.Guest)
    {
        var allowed = CanCancel(at, byStaff);
        if (allowed.IsFailure) return allowed;

        CancelledAt = at;
        Owe(by == CancelledBy.Restaurant ? BookingEmailKind.CancelledByRestaurant : BookingEmailKind.CancelledAsAsked, at);
        return Result.Success();
    }

    public Result CanCancel(DateTimeOffset at, bool byStaff)
    {
        if (CancelledAt is not null || NobodyCame(at)) return Result.Failure(BookingErrors.AlreadyCancelled);
        return ArrivedAt is not null || (!byStaff && at >= StartsAt) ? Result.Failure(BookingErrors.TooLateToCancel) : Result.Success();
    }

    /// <summary>The staff let the guests in, from an hour before their time until half an hour after it.</summary>
    public Result MarkArrived(DateTimeOffset at)
    {
        if (CancelledAt is not null) return Result.Failure(BookingErrors.ArrivedButCancelled);
        if (ArrivedAt is not null) return Result.Failure(BookingErrors.AlreadyArrived);
        if (at < StartsAt.AddMinutes(-EarlyArrival)) return Result.Failure(BookingErrors.TooEarlyToArrive);
        if (at >= NoShowAt) return Result.Failure(BookingErrors.NobodyCame);

        ArrivedAt = at;
        return Result.Success();
    }

    private void Owe(BookingEmailKind kind, DateTimeOffset dueAt) => _emails.Add(new BookingEmail(this, kind, dueAt));
}

/// <summary>One of the places a booking holds.</summary>
public sealed class BookedPlace
{
    // For EF Core.
    private BookedPlace()
    {
    }

    internal BookedPlace(int placeId) => PlaceId = placeId;

    public int BookingId { get; private set; }

    public int PlaceId { get; private set; }
}
