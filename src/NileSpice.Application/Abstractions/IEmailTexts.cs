using NileSpice.Domain.Common;

namespace NileSpice.Application.Abstractions;

public sealed record PasswordResetText(string SiteName, string Subject, string Greeting, string Body, string Button, string Ignore);

public interface IEmailTexts
{
    PasswordResetText PasswordReset(string name, Language language);
}
