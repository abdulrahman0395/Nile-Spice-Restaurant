using Microsoft.Extensions.Logging;
using NileSpice.Application.Abstractions;
using NileSpice.Application.Abstractions.Identity;
using NileSpice.Domain.Bookings;

namespace NileSpice.Application.Bookings;

internal sealed class BookingMail(
    IBookingRepository bookings, IBookingReader reader, IUserAccounts accounts, IEmailWriter writer, IEmailSender sender, IUnitOfWork unitOfWork,
    ILogger<BookingMail> logger) : IBookingMail
{
    private const int Batch = 50;
    private const int KeepDays = 30;

    /// <summary>Works through everything due, a batch at a time. Each email is saved as it is done, so none goes out twice.</summary>
    public async Task SendDueAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        List<BookingEmail> due;
        do
        {
            due = await bookings.ListDueEmailsAsync(now, Batch, cancellationToken);
            foreach (var email in due)
            {
                await SendAsync(email, now, cancellationToken);

                // Saved even while the site is stopping, so an email that went out doesn't go out again after a restart.
                await unitOfWork.SaveChangesAsync(CancellationToken.None);
            }
        }
        while (due.Count == Batch);
    }

    public async Task ForgetOldAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var forgotten = await bookings.ForgetEmailsAsync(now.AddDays(-KeepDays), cancellationToken);
        if (forgotten > 0) logger.LogInformation("Forgot {Count} emails of bookings over for {Days} days", forgotten, KeepDays);
    }

    private async Task SendAsync(BookingEmail email, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var booking = email.Booking;
        // Decided on the booking as it is now, not as the batch found it: the guest may have cancelled since.
        if (!await bookings.RefreshAsync(booking, cancellationToken)) return;
        if (!email.ShouldSend(now))
        {
            email.Dropped(now);
            return;
        }

        try
        {
            var details = await reader.FindAsync(booking.Code, cancellationToken);
            var account = await accounts.FindAsync(booking.UserId, cancellationToken);
            if (details is null || account is null)
            {
                email.Dropped(now);
                return;
            }

            await sender.SendAsync(writer.Booking(email.Kind, details, booking.Language, account.FullName, account.Email), cancellationToken);
            email.Sent(now);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The address stays out of the logs. The account id is enough to find it.
            if (email.Failed(now))
            {
                logger.LogError(exception, "Gave up on the {Kind} email for booking {Code} to account {AccountId}", email.Kind, booking.Code, booking.UserId);
            }
            else
            {
                logger.LogWarning(exception, "Could not send the {Kind} email for booking {Code} to account {AccountId}. Trying again at {DueAt}",
                    email.Kind, booking.Code, booking.UserId, email.DueAt);
            }
        }
    }
}
