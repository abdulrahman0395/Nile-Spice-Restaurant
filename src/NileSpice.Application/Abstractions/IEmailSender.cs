namespace NileSpice.Application.Abstractions;

/// <summary>A picture inside an email, shown where the HTML says <c>cid:</c> and its <see cref="Id"/>.</summary>
public sealed record EmailPicture(string Id, string MediaType, byte[] Bytes);

public sealed record EmailMessage(string FromName, string ToName, string ToAddress, string Subject, string Html, IReadOnlyList<EmailPicture>? Pictures = null);

/// <summary>Strategy pattern: three ways to deliver an email, picked from the settings at startup.</summary>
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}

public static class EmailAddresses
{
    /// <summary>The <c>.test</c> domain can never receive mail, so the sample accounts on it are never sent any.</summary>
    public static bool CanReceive(string address) => !address.EndsWith(".test", StringComparison.OrdinalIgnoreCase);
}
