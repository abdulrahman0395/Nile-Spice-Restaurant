using System.Globalization;
using System.Text.RegularExpressions;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NileSpice.Application.Abstractions;
using NileSpice.Application.Bookings;
using NileSpice.Domain.Bookings;
using NileSpice.Domain.Common;
using NileSpice.Domain.Restaurant;
using NileSpice.Domain.Site;

namespace NileSpice.IntegrationTests;

[Collection("site")]
public class BookingEmailTests(Site site) : IAsyncLifetime
{
    // 7 PM in Cairo.
    private static readonly DateTimeOffset Seven = new(2026, 12, 18, 17, 0, 0, TimeSpan.Zero);
    private const string Confirmed = "Your booking at Nile & Spice is confirmed";
    private const string ComingUp = "Your booking at Nile & Spice is coming up";
    private const string MissedYou = "We missed you at Nile & Spice";
    private readonly List<string> _codes = [];

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => site.Db(db => db.Bookings.Where(b => _codes.Contains(b.Code)).ExecuteDeleteAsync());

    // ---- Sending them

    [Fact]
    public async Task A_booking_is_confirmed_by_email()
    {
        var code = await Book(9);

        await site.SendBookingEmails(DateTimeOffset.UtcNow);
        await site.SendBookingEmails(DateTimeOffset.UtcNow);

        var sent = Assert.Single(MailFor(code));
        var name = await site.Db(db => db.Users.Where(u => u.Email == Site.Customer).Select(u => u.FullName).SingleAsync());
        Assert.Equal((Confirmed, Site.Customer, name), (sent.Subject, sent.ToAddress, sent.ToName));
        Assert.Equal("en", new HtmlParser().ParseDocument(sent.Html).DocumentElement.GetAttribute("lang"));
    }

    [Fact]
    public async Task A_booking_made_on_the_Arabic_page_gets_its_emails_in_Arabic()
    {
        var code = await Book(9, "ar");

        await site.SendBookingEmails(DateTimeOffset.UtcNow);

        var sent = Assert.Single(MailFor(code));
        Assert.Equal("ar", new HtmlParser().ParseDocument(sent.Html).DocumentElement.GetAttribute("lang"));
        Assert.Equal(Language.Arabic, await site.Db(db => db.Bookings.Where(b => b.Code == code).Select(b => b.Language).SingleAsync()));
    }

    [Fact]
    public async Task The_reminder_goes_three_hours_before()
    {
        var code = await Book(9);
        var reminder = (await StartOf(code)).AddHours(-3);

        await site.SendBookingEmails(DateTimeOffset.UtcNow);
        await site.SendBookingEmails(reminder.AddMinutes(-1));
        Assert.Equal([Confirmed], MailFor(code).Select(m => m.Subject));

        await site.SendBookingEmails(reminder.AddMinutes(1));
        Assert.Equal([Confirmed, ComingUp], MailFor(code).Select(m => m.Subject));
    }

    [Fact]
    public async Task A_cancelled_booking_gets_no_reminder()
    {
        var code = await Book(9);
        var customer = await site.OpenAsCustomer();
        await customer.Press($"/bookings/{code}", "Cancel booking");
        var startsAt = await StartOf(code);

        await site.SendBookingEmails(startsAt.AddHours(-3).AddMinutes(1));
        await site.SendBookingEmails(startsAt.AddMinutes(31));

        Assert.Equal(["Your booking at Nile & Spice is cancelled"], MailFor(code).Select(m => m.Subject));
    }

    [Fact]
    public async Task Nobody_came_is_sent_half_an_hour_after_the_start()
    {
        var empty = await Book(9);
        var noShowAt = (await StartOf(empty)).AddMinutes(30);
        var now = DateTimeOffset.UtcNow;
        var came = await Insert(now.AddMinutes(10), now);
        await site.Db(async db =>
        {
            var booking = await db.Bookings.SingleAsync(b => b.Code == came);
            Assert.True(booking.MarkArrived(now).IsSuccess);
            return await db.SaveChangesAsync();
        });

        await site.SendBookingEmails(now);
        await site.SendBookingEmails(noShowAt.AddMinutes(-1));
        Assert.Equal([Confirmed], MailFor(empty).Select(m => m.Subject));

        await site.SendBookingEmails(noShowAt.AddMinutes(1));
        await site.SendBookingEmails(now.AddMinutes(41));
        Assert.Equal([Confirmed, MissedYou], MailFor(empty).Select(m => m.Subject));
        Assert.Equal([Confirmed], MailFor(came).Select(m => m.Subject));
    }

    [Fact]
    public async Task A_booking_cancelled_while_the_emails_go_out_is_not_confirmed()
    {
        var (first, second) = (await Book(9), await Book(10));
        var now = DateTimeOffset.UtcNow;
        string? cancelled = null;

        // Whichever of the two goes out first cancels the other, the way a guest might while a run is under way.
        site.Mail.Sending = async message =>
        {
            var other = message.Html.Contains(first) ? second : message.Html.Contains(second) ? first : null;
            if (other is null || cancelled is not null) return;
            cancelled = other;
            await site.Db(async db =>
            {
                var booking = await db.Bookings.SingleAsync(b => b.Code == other);
                Assert.True(booking.Cancel(now, byStaff: false).IsSuccess);
                return await db.SaveChangesAsync();
            });
        };
        try
        {
            await site.SendBookingEmails(now);
        }
        finally
        {
            site.Mail.Sending = null;
        }

        Assert.NotNull(cancelled);
        Assert.DoesNotContain(MailFor(cancelled), m => m.Subject == Confirmed);
    }

    [Fact]
    public async Task An_email_sent_as_the_site_stops_is_not_sent_again()
    {
        var code = await Book(9);
        using var stopping = new CancellationTokenSource();

        // The site starts shutting down while the confirmation is on its way.
        site.Mail.Sending = message =>
        {
            if (message.Html.Contains(code)) stopping.Cancel();
            return Task.CompletedTask;
        };
        try
        {
            var stopped = await Record.ExceptionAsync(() => site.SendBookingEmails(DateTimeOffset.UtcNow, stopping.Token));
            Assert.True(stopped is null or OperationCanceledException, stopped?.ToString());
        }
        finally
        {
            site.Mail.Sending = null;
        }

        await site.SendBookingEmails(DateTimeOffset.UtcNow);
        Assert.Equal([Confirmed], MailFor(code).Select(m => m.Subject));
    }

    [Fact]
    public async Task A_failed_email_is_tried_again()
    {
        var (first, second) = (await Book(9), await Book(10));
        var now = DateTimeOffset.UtcNow;

        site.Mail.IsDown = true;
        try
        {
            await site.SendBookingEmails(now);
        }
        finally
        {
            site.Mail.IsDown = false;
        }

        var waiting = await site.Db(db => db.Set<BookingEmail>().AsNoTracking()
            .Where(e => (e.Booking.Code == first || e.Booking.Code == second) && e.Kind == BookingEmailKind.Confirmation)
            .Select(e => new { e.Failures, e.DueAt, e.DoneAt }).ToListAsync());
        Assert.Equal(2, waiting.Count);
        Assert.All(waiting, e => Assert.Equal((1, now.AddMinutes(1), (DateTimeOffset?)null), (e.Failures, e.DueAt, e.DoneAt)));
        Assert.Empty(MailFor(first).Concat(MailFor(second)));

        await site.SendBookingEmails(now.AddMinutes(1));
        Assert.Equal([Confirmed], MailFor(first).Select(m => m.Subject));
        Assert.Equal([Confirmed], MailFor(second).Select(m => m.Subject));
    }

    [Fact]
    public async Task Old_email_rows_are_forgotten()
    {
        var now = DateTimeOffset.UtcNow;
        var old = await Insert(now.AddDays(-31).AddHours(-2), now.AddDays(-40));
        var recent = await Insert(now.AddDays(-29).AddHours(-2), now.AddDays(-40));

        await using (var scope = site.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IBookingMail>().ForgetOldAsync(now, CancellationToken.None);
        }

        var left = await site.Db(db => db.Set<BookingEmail>().Where(e => e.Booking.Code == old || e.Booking.Code == recent)
            .Select(e => e.Booking.Code).Distinct().ToListAsync());
        Assert.Equal([recent], left);
    }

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
    public async Task The_address_on_the_band_opens_the_map_in_the_bands_color()
    {
        // Mail apps turn an address into a blue link of their own, which can't be read on the band.
        const string Address = "42 Tahrir St, Downtown, Cairo";
        var (_, page) = await Write(BookingEmailKind.Confirmation);
        var link = Assert.Single(page.QuerySelectorAll("a"), a => a.TextContent == Address);
        Assert.Equal(VisitPart.Default.MapLink, link.GetAttribute("href"));
        var color = Color(link.GetAttribute("style"));
        Assert.NotEmpty(color);
        Assert.Equal(Color(link.ParentElement!.GetAttribute("style")), color);
        Assert.Contains("text-decoration:none", link.GetAttribute("style"));

        // With no map link set, it opens a map search for the address instead of being left for the mail app to color.
        var admin = await site.OpenAsOwner();
        await admin.Fill("/site/visit", ("MapLink", ""));
        try
        {
            var (_, noMap) = await Write(BookingEmailKind.Confirmation);
            var search = Assert.Single(noMap.QuerySelectorAll("a"), a => a.TextContent == Address);
            Assert.Equal("https://www.google.com/maps/search/?api=1&query=42%20Tahrir%20St%2C%20Downtown%2C%20Cairo", search.GetAttribute("href"));
        }
        finally
        {
            await admin.Send("/site", "/site/reset", ("part", nameof(SitePart.Visit)));
        }

        static string Color(string? style) => Regex.Match(style ?? "", "(?:^|;)color:([^;]+)").Groups[1].Value;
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

    /// <summary>Books table 1 at 7 PM, some days ahead, from the booking page in that language.</summary>
    private async Task<string> Book(int daysAhead, string language = "en")
    {
        var day = CairoTime.DateOf(DateTimeOffset.UtcNow).AddDays(daysAhead).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var table = await site.Db(db => db.Places.Where(p => p.RemovedAt == null && p.Kind == PlaceKind.Table && p.Number == 1).Select(p => p.Id).SingleAsync());
        var customer = await site.OpenAs(Site.Customer, Site.CustomerPassword, language);
        var booked = await customer.Send($"/book?day={day}&pick={table}", "/book",
            ("Day", day), ("Time", $"{19 * 60}"), ("Length", "120"), ("Guests", "2"), ("Note", ""), ("Pick", $"{table}"));
        Assert.StartsWith("/bookings/", booked.Location);
        var code = booked.Location!["/bookings/".Length..];
        _codes.Add(code);
        return code;
    }

    /// <summary>A booking made straight in the database, for times the page wouldn't offer.</summary>
    private async Task<string> Insert(DateTimeOffset startsAt, DateTimeOffset now)
    {
        var code = NileSpice.Domain.Bookings.Booking.NewCode();
        _codes.Add(code);
        await site.Db(async db =>
        {
            var userId = await db.Users.Where(u => u.Email == Site.Customer).Select(u => u.Id).SingleAsync();
            var place = await db.Places.Select(p => p.Id).FirstAsync();
            db.Bookings.Add(NileSpice.Domain.Bookings.Booking.Create(code, userId, startsAt, startsAt.AddHours(2), 2, null, [place], now).Value);
            return await db.SaveChangesAsync();
        });
        return code;
    }

    private Task<DateTimeOffset> StartOf(string code) => site.Db(db => db.Bookings.Where(b => b.Code == code).Select(b => b.StartsAt).SingleAsync());

    /// <summary>The tests share one site and one queue, so each looks only at the emails about its own bookings.</summary>
    private List<EmailMessage> MailFor(string code) => [.. site.Mail.All.Where(m => m.Html.Contains(code))];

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
