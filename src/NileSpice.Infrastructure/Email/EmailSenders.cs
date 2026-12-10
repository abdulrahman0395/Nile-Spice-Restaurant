using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;
using NileSpice.Application.Abstractions;

namespace NileSpice.Infrastructure.Email;

internal sealed class SmtpEmailSender(IOptions<EmailOptions> options, ILogger<SmtpEmailSender> logger) : IEmailSender
{
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        if (!EmailAddresses.CanReceive(message.ToAddress))
        {
            logger.LogDebug("An email to a sample address was not sent");
            return;
        }

        var settings = options.Value;
        using var mail = new MimeMessage();
        mail.From.Add(new MailboxAddress(message.FromName, settings.FromAddress));
        mail.To.Add(new MailboxAddress(message.ToName, message.ToAddress));
        mail.Subject = message.Subject;
        var body = new BodyBuilder { HtmlBody = message.Html };
        foreach (var picture in message.Pictures ?? [])
            body.LinkedResources.Add(picture.Id, picture.Bytes, ContentType.Parse(picture.MediaType)).ContentId = picture.Id;
        mail.Body = body.ToMessageBody();

        using var client = new SmtpClient();
        var security = settings.Port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;
        await client.ConnectAsync(settings.Host!, settings.Port, security, cancellationToken);
        if (!string.IsNullOrEmpty(settings.User)) await client.AuthenticateAsync(settings.User, settings.Password ?? "", cancellationToken);
        await client.SendAsync(new SendRequest(mail), cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);
    }
}

/// <summary>For development: saves the email as a web page you can open, with its pictures inside it.</summary>
internal sealed class FolderEmailSender(IOptions<EmailOptions> options, IHostEnvironment environment, ILogger<FolderEmailSender> logger) : IEmailSender
{
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var folder = Path.Combine(environment.ContentRootPath, options.Value.Folder);
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, $"{DateTime.UtcNow:yyyyMMdd-HHmmssfff}.html");
        var html = (message.Pictures ?? []).Aggregate(
            message.Html, (page, picture) => page.Replace($"cid:{picture.Id}", $"data:{picture.MediaType};base64,{Convert.ToBase64String(picture.Bytes)}"));
        await File.WriteAllTextAsync(path, html, cancellationToken);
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
