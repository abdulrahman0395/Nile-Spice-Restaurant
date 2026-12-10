using Microsoft.Extensions.Logging;
using NileSpice.Application.Abstractions;
using NileSpice.Domain.Common;

namespace NileSpice.Infrastructure.Email;

internal sealed class AccountEmails(IEmailSender sender, IEmailWriter writer, ILogger<AccountEmails> logger) : IAccountEmails
{
    public async Task SendPasswordResetAsync(string toName, string toEmail, string link, Language language, CancellationToken cancellationToken)
    {
        try
        {
            await sender.SendAsync(writer.PasswordReset(toName, toEmail, link, language), cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The visitor sees the same page either way, so a mail problem can't reveal who has an account.
            logger.LogError(exception, "Could not send the password reset email");
        }
    }
}
