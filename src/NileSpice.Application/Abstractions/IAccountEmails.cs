using NileSpice.Domain.Common;

namespace NileSpice.Application.Abstractions;

public interface IAccountEmails
{
    Task SendPasswordResetAsync(string toName, string toEmail, string link, Language language, CancellationToken cancellationToken);
}
