using Microsoft.Extensions.Localization;
using NileSpice.Web.Localization;

namespace NileSpice.Web.Models;

/// <summary>The web inbox of an email provider, and the words on its button.</summary>
public sealed record Inbox(Func<IStringLocalizer<UiText>, string> Label, string Url);

/// <summary>Finds the inbox from the address the person typed, never from an account, so it shows nobody whether one exists.</summary>
public static class Inboxes
{
    private static readonly Inbox Gmail = new(text => text["Open Gmail"], "https://mail.google.com/mail/");
    private static readonly Inbox Outlook = new(text => text["Open Outlook"], "https://outlook.live.com/mail/");
    private static readonly Inbox Yahoo = new(text => text["Open Yahoo Mail"], "https://mail.yahoo.com/");
    private static readonly Inbox ICloud = new(text => text["Open iCloud Mail"], "https://www.icloud.com/mail/");
    private static readonly Inbox Proton = new(text => text["Open Proton Mail"], "https://mail.proton.me/");

    private static readonly Dictionary<string, Inbox> ByDomain = new(StringComparer.OrdinalIgnoreCase)
    {
        ["gmail.com"] = Gmail,
        ["googlemail.com"] = Gmail,
        ["outlook.com"] = Outlook,
        ["hotmail.com"] = Outlook,
        ["live.com"] = Outlook,
        ["msn.com"] = Outlook,
        ["yahoo.com"] = Yahoo,
        ["ymail.com"] = Yahoo,
        ["icloud.com"] = ICloud,
        ["me.com"] = ICloud,
        ["mac.com"] = ICloud,
        ["proton.me"] = Proton,
        ["protonmail.com"] = Proton,
        ["pm.me"] = Proton
    };

    public static Inbox? For(string email)
    {
        var at = email.LastIndexOf('@');
        return at < 0 ? null : ByDomain.GetValueOrDefault(email[(at + 1)..]);
    }
}
