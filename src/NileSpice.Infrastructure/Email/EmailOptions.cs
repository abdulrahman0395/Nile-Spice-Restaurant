namespace NileSpice.Infrastructure.Email;

public sealed class EmailOptions
{
    public string FromAddress { get; set; } = "no-reply@nilespice.test";

    /// <summary>Mail server. When empty, no real email is sent.</summary>
    public string? Host { get; set; }

    public int Port { get; set; } = 587;

    public string? User { get; set; }

    public string? Password { get; set; }

    /// <summary>Where emails are saved during development, so links can be opened without a mail server.</summary>
    public string Folder { get; set; } = "App_Data/mail";

    /// <summary>How often the booking emails waiting to go out are sent, in seconds. 0 turns the sending off.</summary>
    public int QueueSeconds { get; set; } = 30;
}
