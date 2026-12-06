using Microsoft.Extensions.Localization;
using NileSpice.Application.Abstractions;
using NileSpice.Application.Bookings;
using NileSpice.Domain.Common;
using NileSpice.Infrastructure.Photos;
using NileSpice.Web.Localization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace NileSpice.Web.Tickets;

/// <summary>The ticket a customer downloads: the booking, its number and the code the staff scan at the door, in the site's colors and letters.</summary>
public sealed class TicketPdf(
    IStringLocalizer<UiText> text, ITextFormat format, ISiteContent site, PhotoFolder photos, IWebHostEnvironment environment)
{
    private const float Mm = 72f / 25.4f;
    private const string Danger = "#b3161f";

    public byte[] Make(BookingDto booking, string link, DateTimeOffset now)
    {
        var content = site.Current;
        var look = content.Look;
        var colors = look.Colors;
        var ink = Color.FromHex(colors.Ink);
        var muted = Color.FromHex(colors.FindMuted().ToString());
        // Arabic on an English ticket, such as a guest's name, takes the letters of the Arabic pages.
        var titleFont = look.TitleFontFor(format.Language);
        var title = TextStyle.Default.FontFamily(titleFont, look.TitleFont).Weight((FontWeight)Theme.TitleWeight(titleFont));
        var (css, status) = text.Status(booking, now);
        var logo = Logo();
        var name = text["Nile & Spice"].Value;
        var rightToLeft = format.Language == Language.Arabic;

        var document = Document.Create(container => container.Page(page =>
        {
            page.Size(PageSizes.A5);
            page.Margin(0);
            page.PageColor(Colors.White);
            page.DefaultTextStyle(style => style.FontFamily(look.TextFontFor(format.Language), look.TextFont).FontSize(11).FontColor(ink).LineHeight(1.3f));
            if (rightToLeft) page.ContentFromRightToLeft();

            page.Header().Column(header =>
            {
                header.Item().Background(Color.FromHex(colors.Main)).PaddingHorizontal(12 * Mm).PaddingVertical(7 * Mm).Row(row =>
                {
                    row.Spacing(4 * Mm);
                    var mark = row.ConstantItem(15 * Mm).Height(15 * Mm);
                    if (logo.Photo is { } photo) mark.Image(photo).FitArea();
                    else mark.Svg(logo.Drawing!).FitArea();
                    row.RelativeItem().AlignMiddle().Text(name).Style(title).FontSize(22).FontColor(Colors.White);
                });
                header.Item().Height(1.6f * Mm).Background(Color.FromHex(colors.Accent));
            });

            page.Content().PaddingHorizontal(12 * Mm).PaddingTop(8 * Mm).Column(body =>
            {
                if (css != "ahead")
                {
                    body.Item().PaddingBottom(1.5f * Mm).Text(status).Bold().FontColor(css == "cancelled" ? Color.FromHex(Danger) : Color.FromHex(colors.Second));
                }

                body.Item().Text(text.PlaceNames(format, booking.Places)).Style(title).FontSize(26);
                body.Item().Text(format.Count("seat", booking.Places.Sum(p => p.Seats))).FontColor(muted);

                body.Item().PaddingTop(5 * Mm).Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.ConstantColumn(24 * Mm);
                        columns.RelativeColumn();
                    });

                    foreach (var (label, value, typed) in Facts(booking))
                    {
                        table.Cell().PaddingVertical(1.2f * Mm).Text(label).FontColor(muted);
                        var cell = table.Cell().PaddingVertical(1.2f * Mm);
                        if (typed) cell = InOwnDirection(cell, value, rightToLeft);
                        cell.Text(line =>
                        {
                            if (rightToLeft) line.AlignRight();
                            else line.AlignLeft();
                            line.Span(value).SemiBold();
                        });
                    }
                });

                body.Item().PaddingVertical(6 * Mm).LineHorizontal(1).LineColor(muted).LineDashPattern([4f, 3f]);

                body.Item().Row(row =>
                {
                    row.Spacing(7 * Mm);
                    row.ConstantItem(36 * Mm).Height(36 * Mm).Svg(BookingQr.Svg(link)).FitArea();
                    row.RelativeItem().AlignMiddle().Column(number =>
                    {
                        number.Item().Text(text["Booking number"].Value).FontColor(muted);
                        number.Item().Text(booking.Code).FontSize(24).Bold().LetterSpacing(.08f);
                        number.Item().PaddingTop(2 * Mm).Text(text["Show this ticket at the door."].Value).FontColor(muted);
                        if (booking.IsWaiting(now)) number.Item().PaddingTop(2 * Mm).Text(text.LateRule(format, booking)).FontSize(9).FontColor(muted);
                    });
                });
            });

            if (content.Visit.IsShown)
            {
                page.Footer().Background(Color.FromHex(colors.Soft)).PaddingHorizontal(12 * Mm).PaddingVertical(5 * Mm).Column(footer =>
                {
                    var address = text["Downtown, Cairo"].Value is { Length: > 0 } second ? text["{0}, {1}", text["42 Tahrir St"], second].Value : text["42 Tahrir St"].Value;
                    footer.Item().Text(address).FontSize(9).FontColor(muted);
                    footer.Item().Inlined(line =>
                    {
                        line.Spacing(5 * Mm);
                        foreach (var phone in content.Visit.Phones) line.Item().ContentFromLeftToRight().Text(phone).FontSize(9).FontColor(muted);
                    });
                });
            }
        }));

        return document.WithMetadata(new DocumentMetadata { Title = text["Booking {0}", booking.Code].Value, Author = name }).GeneratePdf();
    }

    /// <param name="Typed">Written by the customer, in whatever language they like.</param>
    private IEnumerable<(string Label, string Value, bool Typed)> Facts(BookingDto booking)
    {
        yield return (text["Day"].Value, text.DateOf(format, booking.StartsAt), false);
        yield return (text["Time"].Value, text.Span(format, booking), false);
        yield return (text["Stay"].Value, format.Length(booking.Minutes), false);
        yield return (text["Guests"].Value, format.Count("person", booking.Guests), false);
        yield return (text["Name"].Value, booking.CustomerName, true);
        if (booking.Note is { } note) yield return (text["Note"].Value, note, true);
    }

    /// <summary>
    /// Typed words run in the direction of their first letter, so an English note on an Arabic ticket still ends
    /// with its full stop. The page keeps its own side, so they stay next to their label.
    /// </summary>
    private static IContainer InOwnDirection(IContainer container, string typed, bool rightToLeft)
    {
        var own = typed.FirstOrDefault(char.IsLetter) is (>= '֐' and <= 'ࣿ') or (>= 'יִ' and <= 'ﻼ');
        return own == rightToLeft ? container : own ? container.ContentFromRightToLeft() : container.ContentFromLeftToRight();
    }

    /// <summary>The admin's own photo, or the drawn lotus in the site's colors.</summary>
    private (byte[]? Photo, string? Drawing) Logo()
    {
        var look = site.Current.Look;
        if (look.Logo is { } link && Path.Combine(photos.Path, Path.GetFileName(link)) is var file && File.Exists(file))
        {
            return (File.ReadAllBytes(file), null);
        }

        using var reader = new StreamReader(environment.WebRootFileProvider.GetFileInfo("img/logo/mark.svg").CreateReadStream());
        return (null, Theme.Paint(reader.ReadToEnd(), look.Colors));
    }
}
