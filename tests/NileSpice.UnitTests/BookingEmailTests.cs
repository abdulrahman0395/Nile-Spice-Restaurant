using NileSpice.Domain.Bookings;
using NileSpice.Domain.Common;

namespace NileSpice.UnitTests;

public class BookingEmailTests
{
    private static readonly DateTimeOffset Seven = new(2026, 12, 17, 17, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Nine = Seven.AddHours(2);
    private static readonly DateTimeOffset DayBefore = Seven.AddDays(-1);

    private static Booking Booked(DateTimeOffset now, Language language = Language.English) =>
        Booking.Create("ABCDEFGH", Ids.Of(1), Seven, Nine, 2, null, [1], now, language).Value;

    private static BookingEmail Email(Booking booking, BookingEmailKind kind) => Assert.Single(booking.Emails, e => e.Kind == kind);

    [Fact]
    public void Booking_queues_a_confirmation_a_reminder_and_a_nobody_came_email()
    {
        var booking = Booked(DayBefore, Language.Arabic);

        Assert.Equal(Language.Arabic, booking.Language);
        Assert.Equal(
            [(BookingEmailKind.Confirmation, DayBefore), (BookingEmailKind.Reminder, Seven.AddHours(-3)), (BookingEmailKind.NobodyCame, Seven.AddMinutes(30))],
            booking.Emails.Select(e => (e.Kind, e.DueAt)));
        Assert.All(booking.Emails, e => Assert.Null(e.DoneAt));
    }

    [Fact]
    public void A_booking_starting_within_three_hours_gets_no_reminder()
    {
        Assert.DoesNotContain(Booked(Seven.AddHours(-2)).Emails, e => e.Kind == BookingEmailKind.Reminder);
        Assert.DoesNotContain(Booked(Seven.AddHours(-3)).Emails, e => e.Kind == BookingEmailKind.Reminder);
        Assert.Contains(Booked(Seven.AddHours(-3).AddMinutes(-1)).Emails, e => e.Kind == BookingEmailKind.Reminder);
    }

    [Theory]
    [InlineData(CancelledBy.Guest, BookingEmailKind.CancelledAsAsked)]
    [InlineData(CancelledBy.Restaurant, BookingEmailKind.CancelledByRestaurant)]
    public void Cancelling_queues_the_email_for_who_asked(CancelledBy by, BookingEmailKind kind)
    {
        var booking = Booked(DayBefore);
        var at = Seven.AddHours(-1);

        Assert.True(booking.Cancel(at, byStaff: true, by).IsSuccess);
        Assert.Equal(at, Email(booking, kind).DueAt);

        Assert.True(booking.Cancel(at, byStaff: true, by).IsFailure);
        Assert.Equal(4, booking.Emails.Count);
    }

    [Fact]
    public void A_customer_cancelling_gets_the_as_you_asked_email()
    {
        var booking = Booked(DayBefore);

        booking.Cancel(Seven.AddHours(-1), byStaff: false);

        Assert.Equal(Seven.AddHours(-1), Email(booking, BookingEmailKind.CancelledAsAsked).DueAt);
    }

    [Fact]
    public void The_confirmation_is_dropped_once_cancelled_or_over()
    {
        var booking = Booked(DayBefore);
        var confirmation = Email(booking, BookingEmailKind.Confirmation);

        Assert.True(confirmation.ShouldSend(DayBefore));
        Assert.True(confirmation.ShouldSend(Seven.AddMinutes(10)));

        booking.Cancel(DayBefore.AddHours(1), byStaff: false);
        Assert.False(confirmation.ShouldSend(DayBefore.AddHours(1)));

        var arrived = Booked(DayBefore);
        arrived.MarkArrived(Seven.AddMinutes(-50));
        Assert.True(Email(arrived, BookingEmailKind.Confirmation).ShouldSend(Nine.AddMinutes(-1)));
        Assert.False(Email(arrived, BookingEmailKind.Confirmation).ShouldSend(Nine));
    }

    [Fact]
    public void The_reminder_is_dropped_once_cancelled_arrived_or_started()
    {
        var due = Seven.AddHours(-3);
        Assert.True(Email(Booked(DayBefore), BookingEmailKind.Reminder).ShouldSend(due));
        Assert.False(Email(Booked(DayBefore), BookingEmailKind.Reminder).ShouldSend(Seven));

        var cancelled = Booked(DayBefore);
        cancelled.Cancel(due.AddMinutes(-1), byStaff: false);
        Assert.False(Email(cancelled, BookingEmailKind.Reminder).ShouldSend(due));

        var arrived = Booked(DayBefore);
        arrived.MarkArrived(Seven.AddMinutes(-50));
        Assert.False(Email(arrived, BookingEmailKind.Reminder).ShouldSend(Seven.AddMinutes(-40)));
    }

    [Fact]
    public void Nobody_came_is_sent_only_when_nobody_came()
    {
        var late = Seven.AddMinutes(30);
        Assert.True(Email(Booked(DayBefore), BookingEmailKind.NobodyCame).ShouldSend(late));
        Assert.True(Email(Booked(DayBefore), BookingEmailKind.NobodyCame).ShouldSend(late.AddDays(2)));

        var arrived = Booked(DayBefore);
        arrived.MarkArrived(Seven.AddMinutes(10));
        Assert.False(Email(arrived, BookingEmailKind.NobodyCame).ShouldSend(late));

        var cancelled = Booked(DayBefore);
        cancelled.Cancel(Seven.AddMinutes(-5), byStaff: false);
        Assert.False(Email(cancelled, BookingEmailKind.NobodyCame).ShouldSend(late));
    }

    [Fact]
    public void Cancellation_emails_still_go_when_late()
    {
        var booking = Booked(DayBefore);
        booking.Cancel(Seven.AddHours(-1), byStaff: true, CancelledBy.Restaurant);

        Assert.True(Email(booking, BookingEmailKind.CancelledByRestaurant).ShouldSend(Nine.AddDays(1)));
    }

    [Fact]
    public void A_failed_email_waits_1_5_15_60_minutes_then_gives_up()
    {
        var email = Email(Booked(DayBefore), BookingEmailKind.Confirmation);
        var now = DayBefore;

        foreach (var wait in new[] { 1, 5, 15, 60 })
        {
            Assert.False(email.Failed(now));
            Assert.Equal(now.AddMinutes(wait), email.DueAt);
            Assert.Null(email.DoneAt);
            now = email.DueAt;
        }

        Assert.True(email.Failed(now));
        Assert.Equal(5, email.Failures);
        Assert.Equal(EmailOutcome.GaveUp, email.Outcome);
        Assert.Equal(now, email.DoneAt);
    }

    [Fact]
    public void Sent_and_dropped_emails_are_done()
    {
        var booking = Booked(DayBefore);

        Email(booking, BookingEmailKind.Confirmation).Sent(DayBefore);
        Email(booking, BookingEmailKind.Reminder).Dropped(DayBefore);

        Assert.Equal((EmailOutcome.Sent, DayBefore), (Email(booking, BookingEmailKind.Confirmation).Outcome, Email(booking, BookingEmailKind.Confirmation).DoneAt));
        Assert.Equal(EmailOutcome.Dropped, Email(booking, BookingEmailKind.Reminder).Outcome);
    }
}
