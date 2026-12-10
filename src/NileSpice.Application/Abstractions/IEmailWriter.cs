using NileSpice.Application.Bookings;
using NileSpice.Domain.Bookings;
using NileSpice.Domain.Common;

namespace NileSpice.Application.Abstractions;

/// <summary>Writes every email the site sends, in the restaurant's look and the reader's language, ready to send.</summary>
public interface IEmailWriter
{
    EmailMessage PasswordReset(string toName, string toAddress, string link, Language language);

    EmailMessage Booking(BookingEmailKind kind, BookingDto booking, Language language, string toName, string toAddress);
}
