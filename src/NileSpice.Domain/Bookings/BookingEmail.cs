namespace NileSpice.Domain.Bookings;

public enum BookingEmailKind
{
    Confirmation,
    Reminder,
    CancelledAsAsked,
    CancelledByRestaurant,
    NobodyCame
}

public enum EmailOutcome
{
    Sent,
    Dropped,
    GaveUp
}

/// <summary>Who wanted a booking cancelled. Customers cancelling their own bookings are always the guest.</summary>
public enum CancelledBy
{
    Guest,
    Restaurant
}

/// <summary>
/// An email a booking owes its guest. It is saved with the booking change that made it, and sent when it is due. One that
/// would no longer be true by then is dropped instead.
/// </summary>
public sealed class BookingEmail
{
    /// <summary>How many minutes before the start the reminder goes out.</summary>
    public const int ReminderBefore = 180;

    // Minutes to wait after each failure. The one after the last gives up.
    private static readonly int[] Waits = [1, 5, 15, 60];

    // For EF Core.
    private BookingEmail()
    {
    }

    internal BookingEmail(Booking booking, BookingEmailKind kind, DateTimeOffset dueAt) => (Booking, Kind, DueAt) = (booking, kind, dueAt);

    public int Id { get; private set; }

    public int BookingId { get; private set; }

    public Booking Booking { get; private set; } = null!;

    public BookingEmailKind Kind { get; private set; }

    public DateTimeOffset DueAt { get; private set; }

    public DateTimeOffset? DoneAt { get; private set; }

    public EmailOutcome? Outcome { get; private set; }

    public int Failures { get; private set; }

    /// <summary>Whether the email is still true at <paramref name="now"/>. Cancellations stay true however late.</summary>
    public bool ShouldSend(DateTimeOffset now)
    {
        var cancelled = Booking.CancelledAt is not null || Booking.NobodyCame(now);
        return Kind switch
        {
            BookingEmailKind.Confirmation => !cancelled && now < Booking.EndsAt,
            BookingEmailKind.Reminder => !cancelled && Booking.ArrivedAt is null && now < Booking.StartsAt,
            BookingEmailKind.NobodyCame => Booking.NobodyCame(now),
            _ => true
        };
    }

    public void Sent(DateTimeOffset now) => Finish(EmailOutcome.Sent, now);

    public void Dropped(DateTimeOffset now) => Finish(EmailOutcome.Dropped, now);

    /// <summary>Waits longer after each failure. Returns true when it gives up.</summary>
    public bool Failed(DateTimeOffset now)
    {
        Failures++;
        if (Failures > Waits.Length)
        {
            Finish(EmailOutcome.GaveUp, now);
            return true;
        }

        DueAt = now.AddMinutes(Waits[Failures - 1]);
        return false;
    }

    private void Finish(EmailOutcome outcome, DateTimeOffset now) => (Outcome, DoneAt) = (outcome, now);
}
