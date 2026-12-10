using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using NileSpice.Application.Abstractions;
using NileSpice.Application.Bookings;
using NileSpice.Domain.Bookings;
using NileSpice.Domain.Common;
using NileSpice.Web.Localization;
using NileSpice.Web.Tickets;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace NileSpice.Web.Emails;

/// <summary>Every email the site sends, in the restaurant's look and in the language of the person reading it.</summary>
public sealed class EmailWriter(
    IStringLocalizer<UiText> text, IStringLocalizer<CountText> counts, ISiteContent site, SiteLogo siteLogo, IOptions<SiteOptions> options) : IEmailWriter
{
    private const string PictureType = "image/png";

    // Painting the logo takes a moment, and it only changes when the admin changes the look.
    private static Painted? lastLogo;

    public EmailMessage PasswordReset(string toName, string toAddress, string link, Language language) => In(language, format =>
    {
        var name = text["Nile & Spice"].Value;
        return Message(toName, toAddress, new EmailPage(
            language, site.Current.Look.Colors, name, Address(), text["Reset your {0} password", name], text["Reset your password"], text["Hello {0},", toName],
            text["You asked for a new password for your {0} account. Press the button to choose one. The link works for one hour.", name],
            Ticket: null, new EmailButton(text["Choose your new password"], link, Note: null),
            Optional(text["If you didn't ask for this, ignore this email."]), Footer(name, booked: false)));
    });

    public EmailMessage Booking(BookingEmailKind kind, BookingDto booking, Language language, string toName, string toAddress) => In(language, format =>
    {
        var name = text["Nile & Spice"].Value;
        var (places, day, time) = (text.PlaceNames(format, booking.Places), text.DateOf(format, booking.StartsAt), text.Span(format, booking));
        var phones = Phones();
        var open = new EmailButton(text["Open your booking"], BookingQr.Link(options.Value.PublicUrl, booking.Code), Optional(text["The ticket is there to download."]));
        var again = new EmailButton(text["Book another time"], $"{options.Value.PublicUrl.TrimEnd('/')}/book", Note: null);
        var lateRule = text.LateRule(format, booking);

        var (subject, title, message, button, smallPrint, showCode) = kind switch
        {
            BookingEmailKind.Confirmation => (
                text["Your booking at {0} is confirmed", name], text["Your booking is confirmed"],
                text["We're holding {0} for you on {1}, {2}. Show the code below at the door.", places, day, time], open, lateRule, true),
            BookingEmailKind.Reminder => (
                text["Your booking at {0} is coming up", name], text["See you soon"],
                text["A reminder of your booking: {0} on {1}, {2}. Show the code below at the door.", places, day, time], open, lateRule, true),
            BookingEmailKind.CancelledAsAsked => (
                text["Your booking at {0} is cancelled", name], text["Your booking is cancelled"],
                text["As you asked, we cancelled {0} on {1}, {2}.", places, day, time], again,
                phones is null ? null : Optional(text["If you didn't ask for this, call us on {0}.", phones]), false),
            BookingEmailKind.CancelledByRestaurant => (
                text["We had to cancel your booking at {0}", name], text["We're sorry"],
                text["We're sorry, but we had to cancel {0} on {1}, {2}.", places, day, time], again,
                phones is null ? null : Optional(text["Call us on {0} and we'll find you another time.", phones]), false),
            BookingEmailKind.NobodyCame => (
                text["We missed you at {0}", name], text["We missed you"],
                text["Nobody had come by {0}, half an hour after the start, so the booking cancelled itself.", format.Time(BookingText.TimeOfDay(booking.NoShowAt))],
                again, null, false),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "There is no email for this.")
        };

        var ticket = new EmailTicket(
            places, format.Count("seat", booking.Places.Sum(p => p.Seats)), text.Facts(format, booking).ToList(), text["Booking number"], booking.Code,
            showCode ? text["A code to scan at the door"].Value : null);
        var page = new EmailPage(
            language, site.Current.Look.Colors, name, Address(), subject, title, text["Hello {0},", toName], message, ticket, button, smallPrint,
            Footer(name, booked: true));
        return Message(toName, toAddress, page, showCode ? BookingQr.Png(BookingQr.Link(options.Value.PublicUrl, booking.Code)) : null);
    });

    /// <summary>The words come out in the reader's language, whatever language the person who caused the email was using.</summary>
    private T In<T>(Language language, Func<ITextFormat, T> write)
    {
        var before = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language == Language.Arabic ? "ar" : "en");
        try
        {
            return write(TextFormatFactory.For(language, counts, text));
        }
        finally
        {
            CultureInfo.CurrentUICulture = before;
        }
    }

    private EmailMessage Message(string toName, string toAddress, EmailPage page, byte[]? code = null)
    {
        List<EmailPicture> pictures = [new(EmailLayout.Logo, PictureType, Logo())];
        if (code is not null) pictures.Add(new EmailPicture(EmailLayout.Qr, PictureType, code));
        return new EmailMessage(page.SiteName, toName, toAddress, page.Subject, EmailLayout.Render(page), pictures);
    }

    /// <summary>Only while the Visit part is shown on the site, the same as the ticket.</summary>
    private EmailPlace? Address()
    {
        var visit = site.Current.Visit;
        if (!visit.IsShown) return null;
        var address = text["Downtown, Cairo"].Value is { Length: > 0 } second ? text["{0}, {1}", text["42 Tahrir St"], second].Value : text["42 Tahrir St"].Value;
        return new EmailPlace(address, visit.MapLink ?? $"https://www.google.com/maps/search/?api=1&query={Uri.EscapeDataString(address)}");
    }

    /// <summary>Each number kept left to right, so an Arabic sentence doesn't scramble its brackets and plus sign.</summary>
    private string? Phones() =>
        site.Current.Visit is { IsShown: true, Phones.Count: > 0 } visit
            ? string.Join($" {text["or"]} ", visit.Phones.Select(phone => $"⁦{phone}⁩"))
            : null;

    private List<string> Footer(string name, bool booked)
    {
        List<string> lines = [];
        if (Phones() is { } phones && Optional(text["Call us on {0}", phones]) is { } call) lines.Add(call);
        if (booked && Optional(text["You're getting this email because you booked at {0}.", name]) is { } why) lines.Add(why);
        return lines;
    }

    private static string? Optional(string words) => words.Length > 0 ? words : null;

    /// <summary>Mail apps can't be trusted with the photo formats or drawings the site uses, so the logo travels as a PNG.</summary>
    private byte[] Logo()
    {
        var (photo, drawing) = siteLogo.Find();
        var key = Convert.ToHexString(SHA256.HashData(photo ?? Encoding.UTF8.GetBytes(drawing!)));
        if (lastLogo is { } last && last.Key == key) return last.Png;

        var png = Document.Create(document => document.Page(page =>
        {
            page.Size(new PageSize(56, 56));
            page.Margin(0);
            var box = page.Content();
            if (photo is not null) box.Image(photo).FitArea();
            else box.Svg(drawing!).FitArea();
        })).GenerateImages(new ImageGenerationSettings { ImageFormat = ImageFormat.Png, RasterDpi = 216, UseTransparentBackground = true }).First();

        lastLogo = new Painted(key, png);
        return png;
    }

    private sealed record Painted(string Key, byte[] Png);
}
