using System.Net;
using System.Text;
using NileSpice.Domain.Common;
using NileSpice.Domain.Site;

namespace NileSpice.Web.Emails;

/// <summary>The booking in a box like the ticket's, with the code to scan on a stub at its side.</summary>
/// <param name="Facts">Typed values are the guest's own words, in whatever language they wrote them.</param>
/// <param name="QrCaption">Without it, the box has no stub and no code.</param>
public sealed record EmailTicket(
    string Places, string Seats, IReadOnlyList<(string Label, string Value, bool Typed)> Facts, string NumberLabel, string Number, string? QrCaption);

public sealed record EmailButton(string Text, string Link, string? Note);

/// <summary>The restaurant's address and the map it opens.</summary>
public sealed record EmailPlace(string Text, string Map);

public sealed record EmailPage(
    Language Language, Palette Colors, string SiteName, EmailPlace? Address, string Subject, string Title, string Greeting, string Message,
    EmailTicket? Ticket, EmailButton? Button, string? SmallPrint, IReadOnlyList<string> Footer);

/// <summary>
/// One look for every email: the restaurant's band and logo, a white card, and the details in a ticket. Mail apps ignore most
/// of the web, so it is built from tables with the styles written on each piece, and pictures travel inside the email.
/// </summary>
public static class EmailLayout
{
    public const string Logo = "logo";
    public const string Qr = "qr";

    private const string Text = "'Segoe UI', Arial, sans-serif";
    private const string Serif = "Georgia, 'Times New Roman', serif";

    public static string Render(EmailPage page)
    {
        var arabic = page.Language == Language.Arabic;
        var (lang, direction, start, end) = arabic ? ("ar", "rtl", "right", "left") : ("en", "ltr", "left", "right");

        // Gmail has no Arabic serif, so Arabic titles are the text letters made bold.
        var (titleFont, titleWeight) = arabic ? (Text, 700) : (Serif, 400);
        var colors = page.Colors;
        var muted = colors.FindMuted();
        var line = Rgb.Parse(colors.Ink).Mix(Rgb.White, 0.82);
        var onMain = Rgb.White.Mix(Rgb.Parse(colors.Main), 0.15);

        var html = new StringBuilder();
        html.Append($"""
            <!DOCTYPE html>
            <html lang="{lang}" dir="{direction}">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>{Encode(page.Subject)}</title>
            <style>{Phones(line)}</style>
            </head>
            <body style="margin:0;padding:0;background:{colors.Soft}">
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:{colors.Soft}"><tr><td align="center" style="padding:32px 12px">
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="max-width:600px;background:#ffffff;border:1px solid {line};border-radius:14px;border-collapse:separate;overflow:hidden;font-family:{Text};color:{colors.Ink};text-align:{start}">
            <tr><td class="pad" style="background:{colors.Main};padding:22px 32px;border-radius:13px 13px 0 0">
            <table role="presentation" cellpadding="0" cellspacing="0"><tr>
            <td style="padding-{end}:16px;vertical-align:middle"><img src="cid:{Logo}" width="56" height="56" alt="" style="display:block;border:0"></td>
            <td style="vertical-align:middle;text-align:{start}">
            <div style="font-family:{titleFont};font-weight:{titleWeight};font-size:26px;line-height:1.2;color:#ffffff">{Encode(page.SiteName)}</div>
            """);
        // A link of our own in the band's color: mail apps leave it alone, where they'd turn a bare address into a blue link.
        if (page.Address is { } address)
        {
            html.Append($"""<div style="margin-top:4px;font-size:13px;color:{onMain}"><a href="{Encode(address.Map)}" style="color:{onMain};text-decoration:none">{Encode(address.Text)}</a></div>""");
        }
        html.Append($"""
            </td>
            </tr></table>
            </td></tr>
            <tr><td style="height:6px;line-height:6px;font-size:0;background:{colors.Accent}">&nbsp;</td></tr>
            <tr><td class="pad" style="padding:34px 40px 32px">
            <h1 style="margin:0 0 18px;font-family:{titleFont};font-weight:{titleWeight};font-size:30px;line-height:1.25;color:{colors.Main}">{Encode(page.Title)}</h1>
            <p style="margin:0 0 8px;font-size:16px;line-height:1.5">{Encode(page.Greeting)}</p>
            <p style="margin:0 0 26px;font-size:16px;line-height:1.6">{Encode(page.Message)}</p>
            """);

        if (page.Ticket is { } ticket)
        {
            html.Append($"""
                <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="border:1px solid {line};border-radius:14px;border-collapse:separate;background:{colors.Soft}"><tr>
                <td class="facts" style="padding:22px 24px;vertical-align:top;text-align:{start}">
                <div style="font-family:{titleFont};font-weight:{titleWeight};font-size:24px;line-height:1.3">{Encode(ticket.Places)}</div>
                <div style="margin:2px 0 16px;font-size:13px;color:{muted}">{Encode(ticket.Seats)}</div>
                <table role="presentation" cellpadding="0" cellspacing="0" style="font-size:15px;line-height:1.45">
                """);
            foreach (var (label, value, typed) in ticket.Facts)
            {
                var own = typed ? " dir=\"auto\"" : "";
                html.Append($"""<tr><td style="padding:0 0 8px;padding-{end}:14px;color:{muted};vertical-align:top;white-space:nowrap">{Encode(label)}</td><td{own} style="padding:0 0 8px;vertical-align:top">{Encode(value)}</td></tr>""");
            }

            html.Append($"""
                </table>
                <div style="margin-top:10px;padding-top:14px;border-top:1px solid {line}">
                <div style="font-size:13px;color:{muted}">{Encode(ticket.NumberLabel)}</div>
                <div dir="ltr" style="font-family:{Serif};font-size:28px;letter-spacing:3px;color:{colors.Main};text-align:{start}">{Encode(ticket.Number)}</div>
                </div>
                </td>
                """);
            if (ticket.QrCaption is { } caption)
            {
                html.Append($"""
                    <td class="stub" width="176" style="width:176px;padding:22px 18px;background:#ffffff;border-{start}:2px dashed {line};border-top-{end}-radius:13px;border-bottom-{end}-radius:13px;text-align:center;vertical-align:middle">
                    <img src="cid:{Qr}" width="132" height="132" alt="{Encode(caption)}" style="display:block;margin:0 auto;border:0">
                    <div style="margin-top:10px;font-size:12px;line-height:1.4;color:{muted}">{Encode(caption)}</div>
                    </td>
                    """);
            }

            html.Append("</tr></table>");
        }

        if (page.Button is { } button)
        {
            html.Append($"""
                <table role="presentation" cellpadding="0" cellspacing="0" style="margin-top:28px"><tr><td style="border-radius:10px;background:{colors.Main}">
                <a href="{Encode(button.Link)}" style="display:inline-block;padding:14px 28px;font-size:16px;font-weight:600;color:#ffffff;text-decoration:none;border-radius:10px">{Encode(button.Text)}</a>
                </td></tr></table>
                """);
            if (button.Note is { } note) html.Append($"""<p style="margin:10px 0 0;font-size:14px;line-height:1.5;color:{muted}">{Encode(note)}</p>""");
        }

        if (page.SmallPrint is { } small)
        {
            html.Append($"""<p style="margin:28px 0 0;padding-top:20px;border-top:1px solid {line};font-size:14px;line-height:1.6;color:{muted}">{Encode(small)}</p>""");
        }

        html.Append("</td></tr></table>");
        if (page.Footer.Count > 0)
        {
            html.Append($"""<table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="max-width:600px"><tr><td style="padding:20px 24px 0;text-align:center;font-family:{Text};font-size:13px;line-height:1.6;color:{muted}">""");
            foreach (var footer in page.Footer) html.Append($"<div>{Encode(footer)}</div>");
            html.Append("</td></tr></table>");
        }

        html.Append("</td></tr></table>\n</body>\n</html>\n");
        return html.ToString();
    }

    /// <summary>On a phone the code drops below the details instead of squeezing them.</summary>
    private static string Phones(Rgb line) =>
        "@media (max-width: 520px) { .facts { display: block !important; } .stub { display: block !important; width: auto !important; border: 0 !important; border-top: 2px dashed "
        + line + " !important; border-radius: 0 0 13px 13px !important; } .pad { padding-left: 20px !important; padding-right: 20px !important; } }";

    private static string Encode(string text) => WebUtility.HtmlEncode(text).Replace("\n", "<br>");
}
