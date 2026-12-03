using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace NileSpice.Infrastructure.Email;

public sealed record EmailMessage(string FromName, string ToName, string ToAddress, string Subject, string Html);

/// <summary>Strategy pattern: three ways to deliver an email, picked from the settings at startup.</summary>
internal interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}

internal sealed class SmtpEmailSender(IOptions<EmailOptions> options) : IEmailSender
{
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        using var mail = new MimeMessage();
        mail.From.Add(new MailboxAddress(message.FromName, settings.FromAddress));
        mail.To.Add(new MailboxAddress(message.ToName, message.ToAddress));
        mail.Subject = message.Subject;
        mail.Body = new BodyBuilder { HtmlBody = message.Html }.ToMessageBody();

        using var client = new SmtpClient();
        var security = settings.Port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;
        await client.ConnectAsync(settings.Host!, settings.Port, security, cancellationToken);
        if (!string.IsNullOrEmpty(settings.User)) await client.AuthenticateAsync(settings.User, settings.Password ?? "", cancellationToken);
        await client.SendAsync(new SendRequest(mail), cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);
    }
}

/// <summary>For development: saves the email as a web page you can open.</summary>
internal sealed class FolderEmailSender(IOptions<EmailOptions> options, IHostEnvironment environment, ILogger<FolderEmailSender> logger) : IEmailSender
{
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var folder = Path.Combine(environment.ContentRootPath, options.Value.Folder);
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, $"{DateTime.UtcNow:yyyyMMdd-HHmmssfff}.html");
        await File.WriteAllTextAsync(path, message.Html, cancellationToken);
        logger.LogInformation("Email saved to {Path}", path);
    }
}

/// <summary>For a live site with no mail server set up: sends nothing and says so in the log.</summary>
internal sealed class MissingEmailSender(ILogger<MissingEmailSender> logger) : IEmailSender
{
    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        logger.LogError("An email was not sent because Email:Host is not set");
        return Task.CompletedTask;
    }
}
