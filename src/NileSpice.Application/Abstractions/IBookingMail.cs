namespace NileSpice.Application.Abstractions;

/// <summary>The emails bookings owe their guests: sent once due, and forgotten a while after the booking is over.</summary>
public interface IBookingMail
{
    Task SendDueAsync(DateTimeOffset now, CancellationToken cancellationToken);

    Task ForgetOldAsync(DateTimeOffset now, CancellationToken cancellationToken);
}
