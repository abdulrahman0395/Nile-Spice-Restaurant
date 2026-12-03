using System.Net;
using Microsoft.Extensions.Logging;
using NileSpice.Application.Abstractions;
using NileSpice.Domain.Common;

namespace NileSpice.Infrastructure.Email;

internal sealed class AccountEmails(IEmailSender sender, IEmailTexts texts, ISiteContent site, ILogger<AccountEmails> logger) : IAccountEmails
{
    public async Task SendPasswordResetAsync(string toName, string toEmail, string link, Language language, CancellationToken cancellationToken)
    {
        var text = texts.PasswordReset(toName, language);
        var colors = site.Current.Look.Colors;
        var (lang, direction) = language == Language.Arabic ? ("ar", "rtl") : ("en", "ltr");
        var html = $"""
            <!DOCTYPE html>
            <html lang="{lang}" dir="{direction}">
            <head><meta charset="utf-8"><title>{Encode(text.Subject)}</title></head>
            <body style="font-family:Arial,sans-serif;font-size:17px;line-height:1.6;color:{colors.Ink}">
            <p>{Encode(text.Greeting)}</p>
            <p>{Encode(text.Body)}</p>
            <p><a href="{Encode(link)}" style="display:inline-block;padding:12px 24px;border-radius:99px;background:{colors.Main};color:#fff;text-decoration:none">{Encode(text.Button)}</a></p>
            <p>{Encode(text.Ignore)}</p>
            </body>
            </html>
            """;

        try
        {
            await sender.SendAsync(new EmailMessage(text.SiteName, toName, toEmail, text.Subject, html), cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The visitor sees the same page either way, so a mail problem can't reveal who has an account.
            logger.LogError(exception, "Could not send the password reset email");
        }
    }

    private static string Encode(string text) => WebUtility.HtmlEncode(text).Replace("\n", "<br>");
}
