using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;
using Microsoft.Extensions.DependencyInjection;
using NileSpice.Application.Abstractions;
using NileSpice.Application.Bookings;
using NileSpice.Domain.Bookings;
using NileSpice.Domain.Common;
using NileSpice.Domain.Restaurant;
using NileSpice.Domain.Site;

namespace NileSpice.IntegrationTests;

[Collection("site")]
public class BookingEmailTests(Site site)
{
    // 7 PM in Cairo.
    private static readonly DateTimeOffset Seven = new(2026, 12, 18, 17, 0, 0, TimeSpan.Zero);

    // ---- How the emails look

    [Fact]
    public async Task The_confirmation_carries_the_booking_and_its_code()
    {
        var (message, page) = await Write(BookingEmailKind.Confirmation);

        Assert.Equal(("Nile & Spice", "Your booking at Nile & Spice is confirmed", "sara@example.com"), (message.FromName, message.Subject, message.ToAddress));
        Assert.Equal(("en", "ltr"), (page.DocumentElement.GetAttribute("lang"), page.DocumentElement.GetAttribute("dir")));
        var text = page.Body!.TextContent;
        Assert.Contains("Table 6", text);
        Assert.Contains("K7M3QX9P", text);
        Assert.Contains("Friday, 18 December 2026", text);
        Assert.Contains("If nobody has come by 7:30 PM", text);
        Assert.Single(page.QuerySelectorAll("a[href='https://nilespice.test/bookings/K7M3QX9P']"));
        Assert.Equal(["cid:logo", "cid:qr"], page.Images.Select(i => i.GetAttribute("src")));
        Assert.Equal(["logo", "qr"], message.Pictures!.Select(p => p.Id));
        Assert.Equal("image/png", message.Pictures![1].MediaType);
        Assert.Equal([0x89, (byte)'P', (byte)'N', (byte)'G'], message.Pictures[1].Bytes.Take(4));
    }

    [Fact]
    public async Task An_Arabic_booking_gets_its_emails_in_Arabic()
    {
        var (message, page) = await Write(BookingEmailKind.Reminder, Language.Arabic);

        Assert.Equal(("ar", "rtl"), (page.DocumentElement.GetAttribute("lang"), page.DocumentElement.GetAttribute("dir")));
        Assert.Equal("نايل آند سبايس", message.FromName);
        Assert.Contains("رقم الحجز", page.Body!.TextContent);
        Assert.Contains("ترابيزة ٦", page.Body.TextContent);
        Assert.DoesNotContain("Table", page.Body.TextContent);
    }

    [Fact]
    public async Task Cancelled_as_asked_says_to_call_if_it_was_not_you()
    {
        var (_, page) = await Write(BookingEmailKind.CancelledAsAsked);

        Assert.Contains("If you didn't ask for this, call us on", page.Body!.TextContent);
        Assert.Contains("(02) 37022421", page.Body.TextContent);
        Assert.Empty(page.QuerySelectorAll("img[src='cid:qr']"));

        var admin = await site.OpenAsOwner();
        await admin.Fill("/site/visit", ("IsShown", "false"));
        try
        {
            var (_, hidden) = await Write(BookingEmailKind.CancelledByRestaurant);
            Assert.DoesNotContain("37022421", hidden.Body!.TextContent);
            Assert.DoesNotContain("Tahrir", hidden.Body.TextContent);
        }
        finally
        {
            await admin.Send("/site", "/site/reset", ("part", nameof(SitePart.Visit)));
        }
    }

    [Fact]
    public async Task Nobody_came_offers_to_book_again()
    {
        var (message, page) = await Write(BookingEmailKind.NobodyCame);

        Assert.Equal("We missed you at Nile & Spice", message.Subject);
        Assert.Single(page.QuerySelectorAll("a[href='https://nilespice.test/book']"));
        Assert.Contains("half an hour after the start", page.Body!.TextContent);
    }

    [Fact]
    public async Task What_guests_type_is_shown_as_text()
    {
        var booking = Booking() with { Note = "<b>\"Tom & Jerry\"</b>", CustomerName = "<i>Sara</i>" };

        var (_, page) = await Write(BookingEmailKind.Confirmation, Language.English, booking, "<i>Sara</i>");

        Assert.Null(page.QuerySelector("b"));
        Assert.Null(page.QuerySelector("i"));
        Assert.Contains("<b>\"Tom & Jerry\"</b>", page.Body!.TextContent);
        Assert.Contains("Hello <i>Sara</i>,", page.Body.TextContent);
    }

    [Fact]
    public async Task The_password_email_has_the_restaurants_look()
    {
        await using var scope = site.Services.CreateAsyncScope();
        var message = scope.ServiceProvider.GetRequiredService<IEmailWriter>()
            .PasswordReset("Nour", "nour@example.com", "https://nilespice.test/account/reset-password?x=1", Language.English);
        var page = new HtmlParser().ParseDocument(message.Html);

        Assert.Equal("Reset your Nile & Spice password", message.Subject);
        Assert.Single(page.QuerySelectorAll("a[href='https://nilespice.test/account/reset-password?x=1']"));
        Assert.Equal(["cid:logo"], page.Images.Select(i => i.GetAttribute("src")));
        Assert.Contains("42 Tahrir St", page.Body!.TextContent);
    }

    private static BookingDto Booking() =>
        new("K7M3QX9P", Seven, Seven.AddHours(2), 4, null, [new PlaceDto(1, PlaceKind.Table, 6, 6, 0, 0)], Seven.AddDays(-1), null, null, Guid.NewGuid(), "Sara", null);

    private async Task<(EmailMessage Message, IHtmlDocument Page)> Write(
        BookingEmailKind kind, Language language = Language.English, BookingDto? booking = null, string name = "Sara")
    {
        await using var scope = site.Services.CreateAsyncScope();
        var message = scope.ServiceProvider.GetRequiredService<IEmailWriter>().Booking(kind, booking ?? Booking(), language, name, "sara@example.com");
        return (message, new HtmlParser().ParseDocument(message.Html));
    }
}
