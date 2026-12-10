using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NileSpice.Application.Abstractions;
using NileSpice.Domain.Activities;
using NileSpice.Domain.Bookings;
using NileSpice.Domain.Restaurant;
using NileSpice.Domain.Site;
using NileSpice.Domain.Users;
using NileSpice.Web.Tickets;
using UglyToad.PdfPig;

namespace NileSpice.IntegrationTests;

[Collection("site")]
public partial class BookingTests(Site site) : IAsyncLifetime
{
    private const int SevenPm = 19 * 60;
    private const string Taken = "Someone just booked that place for some of that time. Pick another one.";

    private readonly DateOnly _today = CairoTime.DateOf(DateTimeOffset.UtcNow);
    private readonly List<string> _newPeople = [];
    private List<Place> _floor = [];
    private long _historyBefore;

    // A week ahead, so the whole evening is still to come whenever the tests run.
    private DateOnly BookingDay => _today.AddDays(7);

    public async Task InitializeAsync()
    {
        _floor = await site.Db(db => db.Places.AsNoTracking().Where(p => p.RemovedAt == null).ToListAsync());
        _historyBefore = await site.Db(db => db.Activities.MaxAsync(a => (long?)a.Id)) ?? 0;
    }

    // The tests share one site, so each takes its bookings away and puts the floor back.
    public async Task DisposeAsync()
    {
        await site.Db(db => db.Bookings.ExecuteDeleteAsync());
        foreach (var place in _floor)
        {
            await site.Db(db => db.Places.Where(p => p.Id == place.Id).ExecuteUpdateAsync(set => set
                .SetProperty(p => p.Seats, place.Seats).SetProperty(p => p.RemovedAt, (DateTimeOffset?)null)));
        }

        foreach (var email in _newPeople) await site.RemovePerson(email);
    }

    [Fact]
    public async Task Anyone_can_look_at_the_floor_and_a_visitor_signs_in_to_book()
    {
        var visitor = site.Open();
        var page = await visitor.Get(Floor(pick: [Table(1)]));

        var states = States(page);
        Assert.Equal(14, states.Count);
        Assert.Equal("picked", states["Table 1"]);
        Assert.Equal(["free for you"], Tables(states, 2, 3, 4, 5));
        Assert.Equal(["kept for a bigger group"], Tables(states, 6, 7, 8, 9, 10, 11, 12).Concat(Rooms(states)).Distinct().ToArray());

        var ticket = page.Html.QuerySelector("#ticket")!;
        Assert.Contains("Table 1", ticket.TextContent);
        Assert.Contains("7:00 PM to 9:00 PM", ticket.TextContent);
        Assert.Null(ticket.QuerySelector("form"));
        var back = Floor(pick: [Table(1)]) + "#ticket";
        Assert.Equal($"/account/sign-in?returnUrl={Uri.EscapeDataString(back)}", ticket.QuerySelector("a.btn")!.GetAttribute("href"));

        // What they picked is still picked once they're in.
        Assert.Equal(back, (await visitor.SignIn(Site.Customer, Site.CustomerPassword, back)).Location);
        Assert.Contains("Book this table", (await visitor.Get(back)).Html.QuerySelector("#ticket form")!.TextContent);

        // The script asks for the part that changes only.
        var part = await visitor.GetFromScript(Floor(guests: 3));
        Assert.Null(part.Html.QuerySelector("header, footer, h1"));
        Assert.Equal(["free for you"], Tables(States(part), 6, 7, 8, 9));
    }

    [Fact]
    public async Task How_long_goes_up_and_down_half_an_hour_at_a_time()
    {
        var visitor = site.Open();
        static string Shown(Page page, string stepper) => page.Html.QuerySelector($"#when {stepper} output")!.TextContent.Trim();
        static string? Button(Page page, string key) => page.Html.QuerySelector($"#when a[data-key={key}]")?.GetAttribute("href");
        static string Time(Page page) => page.Html.QuerySelector("#when a.chip[aria-current=true][data-key^=time]")!.TextContent.Trim();

        // Half an hour either way, and the other choices stay.
        var page = await visitor.Get(Floor(guests: 3));
        Assert.Equal("2 hours", Shown(page, ".stepper--words"));
        foreach (var (key, length) in new[] { ("shorter", "1½ hours"), ("longer", "2½ hours") })
        {
            var next = await visitor.Get(Button(page, key)!);
            Assert.Equal((length, "3", "7:00 PM"), (Shown(next, ".stepper--words"), Guests(next), Time(next)));
        }

        // From 1 hour up to closing time, and no further either way.
        var shortest = await visitor.Get(Floor(length: 60));
        Assert.Equal(("1 hour", null), (Shown(shortest, ".stepper--words"), Button(shortest, "shorter")));
        Assert.NotNull(Button(shortest, "longer"));
        var closes = await ClosingTime(BookingDay);
        var longest = await visitor.Get(Floor(length: closes - SevenPm));
        Assert.Equal(("7:00 PM", null), (Time(longest), Button(longest, "longer")));
        Assert.NotNull(Button(longest, "shorter"));

        // A family can stay from lunch until we close.
        var hours = (closes - 13 * 60) / 60;
        var allDay = await visitor.Get(Floor(time: 13 * 60, length: closes - 13 * 60));
        Assert.Equal(($"{hours} hours", "1:00 PM", null), (Shown(allDay, ".stepper--words"), Time(allDay), Button(allDay, "longer")));
        var halfLess = await visitor.Get(Button(allDay, "shorter")!);
        Assert.Equal(($"{hours - 1}½ hours", "1:00 PM"), (Shown(halfLess, ".stepper--words"), Time(halfLess)));
        Assert.NotNull(Button(halfLess, "longer"));
    }

    [Fact]
    public async Task Visitors_type_how_many_they_are_in_either_kind_of_digits()
    {
        var visitor = site.Open();
        var page = await visitor.Get(Floor(guests: 3, pick: [Table(6)]));
        Assert.Equal("3", Guests(page));

        // The box sends the other choices with the number, so they stay.
        var sent = page.Html.QuerySelectorAll("#when form:has(#guests) input[type=hidden]").Select(i => $"{i.GetAttribute("name")}={i.GetAttribute("value")}").ToList();
        Assert.Equal([$"day={Iso(BookingDay)}", $"time={SevenPm}", "length=120", $"pick={Table(6)}"], sent);

        // Too many becomes the most the site books, and what isn't a number the usual two.
        foreach (var (typed, shown) in new[] { ("5", "5"), ("٥", "5"), (" 12 ", "12"), ("0", "1"), ("99999999999", "20"), ("five", "2"), ("", "2") })
        {
            var next = await visitor.Get($"/book?{string.Join('&', sent)}&guests={Uri.EscapeDataString(typed)}");
            Assert.Equal((shown, "7:00 PM"), (Guests(next), ChosenTime(next)));
        }
    }

    [Fact]
    public async Task A_customer_books_a_table_and_finds_it_in_their_bookings()
    {
        var customer = await site.OpenAsCustomer();
        var booked = await customer.Press(Floor(pick: [Table(1)]), "Book this table");
        var code = Code(booked);

        var ticket = await customer.Get(booked.Location!);
        Assert.Contains($"Booked. Table 1 is yours on {LongDate(BookingDay)}, 7:00 PM to 9:00 PM.", ticket.Text);
        Assert.Equal("Table 1", ticket.Heading);
        Assert.Equal("Coming up", Status(ticket));
        Assert.Equal(code, ticket.Html.QuerySelector(".ticket--page code")!.TextContent);
        Assert.NotNull(ticket.Html.QuerySelector(".ticket--page form"));

        var saved = await Saved(code);
        Assert.Equal((2, CairoTime.At(BookingDay, SevenPm), CairoTime.At(BookingDay, SevenPm + 120), (string?)null), (saved.Guests, saved.StartsAt, saved.EndsAt, saved.Note));
        Assert.Equal([Table(1)], saved.Places.Select(p => p.PlaceId));
        Assert.Equal(await UserId(Site.Customer), saved.UserId);
        Assert.Equal([$"BookTable ok Table 1 ({code})"], await History(ActivityKind.BookTable));

        var mine = (await customer.Get("/account/bookings")).Html.QuerySelector("[aria-labelledby=upcoming-title]")!;
        Assert.Contains(LongDate(BookingDay), mine.TextContent);
        Assert.Equal($"/bookings/{code}", mine.QuerySelector("a.booking-item__name")!.GetAttribute("href"));
        Assert.Contains("/account/bookings", (await customer.Get("/account/profile")).Html.QuerySelectorAll("main a").Select(a => a.GetAttribute("href")));

        // Others see when it's free again, and that time is one click away.
        var other = site.Open();
        var floor = await other.Get(Floor());
        Assert.Equal("booked, free from 9:00 PM", States(floor)["Table 1"]);
        var later = floor.Html.QuerySelector($"a[data-key='place-{Table(1)}']")!;
        Assert.Equal(Floor(time: 21 * 60, pick: [Table(1)]) + "#ticket", later.GetAttribute("href"));
        Assert.Equal("Free from 9:00 PM", later.QuerySelector(".tb__free")!.TextContent);

        Assert.Equal("booked, free from 9:00 PM", States(await other.Get(Floor(time: 18 * 60)))["Table 1"]);
        Assert.Equal("free for you", States(await other.Get(Floor(time: 17 * 60)))["Table 1"]);
        Assert.Equal("free for you", States(await other.Get(Floor(time: 21 * 60)))["Table 1"]);
    }

    [Fact]
    public async Task A_place_is_booked_once_and_a_customer_has_three_bookings_coming_up_at_most()
    {
        var customer = await site.OpenAsCustomer();
        var other = await NewCustomer();
        Code(await customer.Press(Floor(pick: [Table(1)]), "Book this table"));

        // Someone who opened the page before it was booked
        Assert.Equal(Taken, Problem(await Send(other, SevenPm + 60, 120, 2, [Table(1)])));

        Assert.Equal("You already have a booking at that time.", Problem(await Send(customer, SevenPm + 90, 60, 2, [Table(2)])));
        var hour = Code(await Send(customer, SevenPm + 120, 60, 2, [Table(1)]));
        Assert.Equal(CairoTime.At(BookingDay, SevenPm + 180), (await Saved(hour)).EndsAt);
        Code(await Send(customer, 12 * 60, 60, 2, [Table(1)]));
        Assert.Equal(
            "You can have 3 bookings coming up at once. Cancel one to book another.",
            Problem(await Send(customer, 14 * 60, 60, 2, [Table(2)])));

        var customerId = await UserId(Site.Customer);
        Assert.Equal(3, await site.Db(db => db.Bookings.CountAsync(b => b.UserId == customerId)));
    }

    [Fact]
    public async Task Customers_pressing_at_the_same_moment_cant_all_get_the_table()
    {
        var customers = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => NewCustomer()));

        var pages = await Task.WhenAll(customers.Select(c => Send(c, SevenPm, 120, 2, [Table(1)])));

        Assert.Single(pages, p => p.Location is not null);
        Assert.All(pages.Where(p => p.Location is null), p => Assert.Equal(Taken, Problem(p)));
        Assert.Equal(1, await site.Db(db => db.Bookings.CountAsync()));
    }

    [Fact]
    public async Task Bigger_tables_open_up_only_when_the_ones_for_two_are_taken()
    {
        await Insert(Site.Owner, CairoTime.At(BookingDay, SevenPm), 120, 10, [Table(1), Table(2), Table(3), Table(4), Table(5)]);
        var customer = await site.OpenAsCustomer();

        var states = States(await customer.Get(Floor()));
        Assert.Equal(["booked, free from 9:00 PM"], Tables(states, 1, 2, 3, 4, 5));
        Assert.Equal(["free for you"], Tables(states, 6, 7, 8, 9));
        Assert.Equal(["kept for a bigger group"], Tables(states, 10, 11, 12).Concat(Rooms(states)).Distinct().ToArray());

        Assert.Equal("kept for a bigger group", States(await customer.Get(Floor(pick: [Table(10)])))["Table 10"]);
        Assert.Equal("That place is kept for bigger groups. Pick one closer to your size.", Problem(await Send(customer, SevenPm, 120, 2, [Table(10)])));
        Assert.Equal(Taken, Problem(await Send(customer, SevenPm, 120, 2, [Table(2)])));
        Assert.Equal("One table or room is enough for your group.", Problem(await Send(customer, SevenPm, 120, 2, [Table(6), Table(7)])));

        var booked = await customer.Press(Floor(pick: [Table(6)]), "Book this table");
        Assert.Contains("Booked. Table 6 is yours", (await customer.Get(booked.Location!)).Text);
    }

    [Fact]
    public async Task A_big_group_pushes_tables_together_when_no_room_is_free()
    {
        var customer = await site.OpenAsCustomer();
        var states = States(await customer.Get(Floor(guests: 9)));
        Assert.Equal("free for you", states["Family room 2"]);
        Assert.Equal("not enough seats for 9 people", states["Family room 1"]);
        Assert.Equal(["not enough seats for 9 people"], Tables(states, 1, 6, 10));

        await Insert(Site.Owner, CairoTime.At(BookingDay, SevenPm - 60), 240, 20, [Room(1), Room(2)]);
        var page = await customer.Get(Floor(guests: 9));
        Assert.Contains("No single table or room is free for 9 people then, so pick tables and we'll push them together.", page.Text);
        Assert.Contains("Pick tables to push together", page.Html.QuerySelector("#floor-title")!.TextContent);
        Assert.Equal(["free for you"], Tables(States(page), 1, 6, 10, 11, 12));

        var one = await customer.Get(Floor(guests: 9, pick: [Table(10)]));
        Assert.Contains("5 seats so far. Pick more tables until there's room for 9 people.", one.Text);
        Assert.Null(one.Html.QuerySelector("#ticket form"));
        var more = one.Html.QuerySelector($"a[data-key='place-{Table(11)}']")!;
        Assert.Equal(Floor(guests: 9, pick: [Table(10), Table(11)]) + "#ticket", more.GetAttribute("href"));

        Assert.Equal("Those don't seat everyone yet. Pick more.", Problem(await Send(customer, SevenPm, 120, 9, [Table(10)])));
        Assert.Equal("You don't need all of those. Leave one out.", Problem(await Send(customer, SevenPm, 120, 9, [Table(10), Table(11), Table(12)])));

        var booked = await customer.Press(Floor(guests: 9, pick: [Table(10), Table(11)]), "Book these tables");
        Assert.Contains("Booked. Table 10 + Table 11 is yours", (await customer.Get(booked.Location!)).Text);
        Assert.Equal([Table(10), Table(11)], (await Saved(Code(booked))).Places.Select(p => p.PlaceId).Order());
    }

    [Fact]
    public async Task A_big_family_takes_both_family_rooms()
    {
        var customer = await site.OpenAsCustomer();
        var page = await customer.Get(Floor(guests: 14));
        Assert.Contains("No single table or room is free for 14 people then. Pick tables and we'll push them together, or pick family rooms that seat you all.", page.Text);
        Assert.Contains("Pick tables or family rooms", page.Html.QuerySelector("#floor-title")!.TextContent);
        Assert.Equal(["free for you", "free for you"], Rooms(States(page)));

        var one = await customer.Get(Floor(guests: 14, pick: [Room(2)]));
        Assert.Contains("12 seats so far. Pick more rooms until they seat 14 people.", one.Text);

        // Picking a table lets go of the room, since a room and a table are apart.
        var table = await customer.Get(Floor(guests: 14, pick: [Room(2), Table(10)]));
        Assert.Equal("Table 10", table.Html.QuerySelector(".ticket__name")!.TextContent.Trim());
        Assert.Equal("Pick tables or family rooms, not both.", Problem(await Send(customer, SevenPm, 120, 14, [Room(2), Table(10), Table(11)])));

        var booked = await customer.Press(Floor(guests: 14, pick: [Room(1), Room(2)]), "Book these rooms");
        Assert.Contains("Booked. Family room 1 + Family room 2 is yours", (await customer.Get(booked.Location!)).Text);
        Assert.Equal([Room(1), Room(2)], (await Saved(Code(booked))).Places.Select(p => p.PlaceId).Order());
    }

    [Fact]
    public async Task The_site_books_as_many_as_the_family_rooms_seat_together()
    {
        // The rooms seat 8 and 12, so a bigger number comes down to 20.
        var visitor = site.Open();
        var most = await visitor.Get(Floor(guests: 25));
        Assert.Equal("20", Guests(most));
        Assert.Null(most.Html.QuerySelector("#when a[data-key=more]"));
        Assert.Contains("More than 20? Call us and we'll set it up.", most.Text);

        // Two more seats in a room, two more people.
        var room = Room(1);
        await site.Db(db => db.Places.Where(p => p.Id == room).ExecuteUpdateAsync(set => set.SetProperty(p => p.Seats, 10)));
        Assert.Equal("22", Guests(await visitor.Get(Floor(guests: 25))));
        var customer = await site.OpenAsCustomer();
        Assert.Equal("A booking is for 1 person up to as many as all our family rooms seat. For more, call us.",
            Problem(await Send(customer, SevenPm, 120, 23, [Room(1), Room(2)])));
    }

    [Fact]
    public async Task A_customer_cancels_and_the_table_is_free_again()
    {
        var customer = await site.OpenAsCustomer();
        var code = Code(await customer.Press(Floor(pick: [Table(1)]), "Book this table"));

        var cancelled = await customer.Press($"/bookings/{code}", "Cancel booking");
        Assert.Equal($"/bookings/{code}", cancelled.Location);
        var page = await customer.Get(cancelled.Location!);
        Assert.Contains($"Booking {code} cancelled.", page.Text);
        Assert.Equal("Cancelled", Status(page));
        Assert.Null(page.Html.QuerySelector(".ticket--page form"));
        Assert.NotNull((await Saved(code)).CancelledAt);
        Assert.Equal([$"CancelBooking ok Table 1 ({code})"], await History(ActivityKind.CancelBooking));

        // A second press, from a page left open
        var again = await customer.Send($"/bookings/{code}", $"/bookings/{code}/cancel");
        Assert.Contains("That booking was already cancelled.", (await customer.Get(again.Location!)).Text);

        var mine = await customer.Get("/account/bookings");
        Assert.Contains("Nothing coming up.", mine.Text);
        Assert.Contains(code, mine.Html.QuerySelector("[aria-labelledby=earlier-title]")!.TextContent);

        Assert.Equal("free for you", States(await customer.Get(Floor()))["Table 1"]);
        Code(await customer.Press(Floor(pick: [Table(1)]), "Book this table"));
    }

    [Fact]
    public async Task Right_after_booking_the_page_points_to_the_inbox()
    {
        const string OnTheWay = "The details are on their way to your email.";
        var gmail = await NewCustomer("gmail.com");
        var booked = (await gmail.Press(Floor(pick: [Table(1)]), "Book this table")).Location!;

        var first = await gmail.Get(booked);
        Assert.Contains(OnTheWay, first.Text);
        Assert.Equal(["https://mail.google.com/mail/"], first.Html.QuerySelectorAll("main a[target=_blank]").Select(a => a.GetAttribute("href")));

        var later = await gmail.Get(booked);
        Assert.DoesNotContain(OnTheWay, later.Text);
        Assert.Empty(later.Html.QuerySelectorAll("main a[target=_blank]"));

        // An address with no inbox to open still hears the email is coming.
        var other = await NewCustomer();
        var shown = await other.Get((await other.Press(Floor(pick: [Table(2)]), "Book this table")).Location!);
        Assert.Contains(OnTheWay, shown.Text);
        Assert.Empty(shown.Html.QuerySelectorAll("main a[target=_blank]"));
    }

    [Fact]
    public async Task Staff_say_who_wanted_someone_elses_booking_cancelled()
    {
        var at = CairoTime.At(BookingDay, SevenPm);
        var (asked, ours, unsaid) = (await Insert(Site.Customer, at, 120, 2, [Table(1)]), await Insert(Site.Customer, at, 120, 2, [Table(2)]),
            await Insert(Site.Customer, at, 120, 2, [Table(3)]));
        var host = await site.OpenAsStaff(Roles.Host);

        var page = await host.Get($"/bookings/{asked}");
        Assert.Equal(["The guest asked", "We're cancelling it"], CancelButtons(page));
        Assert.Contains("We'll email the guest.", page.Html.QuerySelector("form[action$='/cancel']")!.GetAttribute("data-confirm-text"));

        Assert.Contains($"Booking {asked} cancelled.", (await host.Get((await host.Press($"/bookings/{asked}", "The guest asked")).Location!)).Text);
        await host.Press($"/bookings/{ours}", "We're cancelling it");
        Assert.Equal(BookingEmailKind.CancelledAsAsked, await Cancellation(asked));
        Assert.Equal(BookingEmailKind.CancelledByRestaurant, await Cancellation(ours));

        // From a page left open from before the choice, the post doesn't say.
        var refused = await host.Send($"/bookings/{unsaid}", $"/bookings/{unsaid}/cancel");
        Assert.Contains("Say who wanted it cancelled: the guest or the restaurant.", (await host.Get(refused.Location!)).Text);
        Assert.Null((await Saved(unsaid)).CancelledAt);
    }

    [Fact]
    public async Task Cancelling_your_own_booking_needs_no_choice()
    {
        var customer = await site.OpenAsCustomer();
        var code = Code(await customer.Press(Floor(pick: [Table(1)]), "Book this table"));
        Assert.Equal(["Cancel booking"], CancelButtons(await customer.Get($"/bookings/{code}")));
        await customer.Press($"/bookings/{code}", "Cancel booking");
        Assert.Equal(BookingEmailKind.CancelledAsAsked, await Cancellation(code));

        // Staff who booked for themselves are the guest too.
        var own = await Insert(Site.Host, CairoTime.At(BookingDay, SevenPm), 120, 2, [Table(2)]);
        var host = await site.OpenAsStaff(Roles.Host);
        Assert.Equal(["Cancel booking"], CancelButtons(await host.Get($"/bookings/{own}")));
        await host.Send($"/bookings/{own}", $"/bookings/{own}/cancel");
        Assert.Equal(BookingEmailKind.CancelledAsAsked, await Cancellation(own));
    }

    [Fact]
    public async Task Only_its_customer_and_the_staff_see_a_booking_and_admins_cancel_one_that_started()
    {
        var customer = await site.OpenAsCustomer();
        var code = Code(await customer.Press(Floor(pick: [Table(1)]), "Book this table"));
        var stranger = await NewCustomer();
        var employee = await site.OpenAsWaiter();
        var admin = await site.OpenAsOwner();

        Assert.StartsWith("/account/sign-in", (await site.Open().Get($"/bookings/{code}")).Location);
        Assert.Equal(404, (await stranger.Get($"/bookings/{code}")).Code);
        Assert.Equal(404, (await stranger.Send("/book", $"/bookings/{code}/cancel")).Code);
        Assert.Contains("You haven't booked a table yet.", (await stranger.Get("/account/bookings")).Text);

        var seen = await employee.Get($"/bookings/{code}");
        Assert.Contains("Demo Customer", seen.Text);
        Assert.Null(seen.Html.QuerySelector(".ticket--page form"));
        Assert.Equal($"/bookings?day={Iso(BookingDay)}", seen.Html.QuerySelector("a.back")!.GetAttribute("href"));
        Assert.Equal(404, (await employee.Send($"/bookings/{code}", $"/bookings/{code}/cancel")).Code);
        Assert.Null((await Saved(code)).CancelledAt);
        Assert.NotNull((await admin.Get($"/bookings/{code}")).Html.QuerySelector(".ticket--page form"));

        // Once it starts, the customer can't cancel. The staff can until half an hour in, for guests who call to say they can't come.
        var started = await Insert(Site.Customer, DateTimeOffset.UtcNow.AddMinutes(-10), 120, 2, [Table(2)]);
        var ongoing = await customer.Get($"/bookings/{started}");
        Assert.Equal("Going on now", Status(ongoing));
        Assert.Null(ongoing.Html.QuerySelector(".ticket--page form"));
        var refused = await customer.Send($"/bookings/{started}", $"/bookings/{started}/cancel");
        Assert.Contains("It's too late to cancel that booking.", (await customer.Get(refused.Location!)).Text);

        var byAdmin = await admin.Press($"/bookings/{started}", "The guest asked");
        Assert.Contains($"Booking {started} cancelled.", (await admin.Get(byAdmin.Location!)).Text);
        Assert.NotNull((await Saved(started)).CancelledAt);
    }

    [Fact]
    public async Task Hosts_see_the_guests_number_and_cancel_while_waiters_only_let_guests_in()
    {
        var email = $"{Guid.NewGuid():N}@example.test";
        _newPeople.Add(email);
        var guest = site.Open();
        await guest.Register(email);
        await site.Db(db => db.Users.Where(u => u.Email == email).ExecuteUpdateAsync(set => set.SetProperty(u => u.PhoneNumber, "+2" + Site.NewPhone())));
        var code = Code(await guest.Press(Floor(pick: [Table(1)]), "Book this table"));
        var (booking, day) = ($"/bookings/{code}", $"/bookings?day={Iso(BookingDay)}");

        // Waiters see who booked, but not their number, and can't cancel for them.
        var waiter = await site.OpenAsWaiter();
        foreach (var page in new[] { await waiter.Get(booking), await waiter.Get(day) })
        {
            Assert.Contains("Test Person", page.Text);
            Assert.Null(page.Html.QuerySelector("main a[href^='tel:']"));
            Assert.Null(page.Html.QuerySelector("main form[action$='/cancel']"));
        }

        Assert.Equal(404, (await waiter.Send(booking, $"{booking}/cancel")).Code);
        Assert.Null((await Saved(code)).CancelledAt);

        // Chefs don't see bookings at all.
        Assert.Equal(404, (await (await site.OpenAsStaff(Roles.Chef)).Get(booking)).Code);

        // Hosts can call the guest and cancel.
        var host = await site.OpenAsStaff(Roles.Host);
        Assert.All(new[] { await host.Get(booking), await host.Get(day) }, page => Assert.NotNull(page.Html.QuerySelector("main a[href^='tel:+20']")));
        var cancelled = await host.Press(booking, "The guest asked");
        Assert.Contains($"Booking {code} cancelled.", (await host.Get(cancelled.Location!)).Text);
        Assert.NotNull((await Saved(code)).CancelledAt);
    }

    [Fact]
    public async Task The_staff_see_each_days_bookings_and_a_late_night_one_stays_with_its_evening()
    {
        var customer = await site.OpenAsCustomer();
        var code = Code(await customer.Press(Floor(pick: [Table(1)]), "Book this table"));
        var friday = Enumerable.Range(8, 7).Select(_today.AddDays).Single(d => d.DayOfWeek == DayOfWeek.Friday);
        var late = await Insert(Site.Customer, CairoTime.At(friday, 25 * 60), 60, 4, [Table(10)]);

        var employee = await site.OpenAsWaiter();
        var list = await employee.Get($"/bookings?day={Iso(BookingDay)}");
        Assert.Contains("1 booking for 2 people", list.Text);
        var item = Assert.Single(list.Html.QuerySelectorAll(".booking-item")).TextContent;
        Assert.All(new[] { "Table 1", "7:00 PM to 9:00 PM", "Demo Customer", code, "Coming up" }, words => Assert.Contains(words, item));
        Assert.Null(list.Html.QuerySelector(".booking-item form"));
        Assert.Contains("No bookings for this day.", (await employee.Get($"/bookings?day={Iso(BookingDay.AddDays(-1))}")).Text);

        // 1 AM after Friday is still Friday night.
        Assert.Contains("1:00 AM to 2:00 AM", (await employee.Get($"/bookings?day={Iso(friday)}")).Html.QuerySelector(".booking-item")!.TextContent);
        Assert.DoesNotContain(late, (await employee.Get($"/bookings?day={Iso(friday.AddDays(1))}")).Text);
        Assert.Contains("1:00 AM to 2:00 AM", (await customer.Get($"/bookings/{late}")).Text);

        var admin = await site.OpenAsOwner();
        var cancelled = await admin.Press($"/bookings?day={Iso(BookingDay)}", "We're cancelling it");
        Assert.Equal($"/bookings?day={Iso(BookingDay)}", cancelled.Location);
        var after = await admin.Get(cancelled.Location!);
        Assert.Contains($"Booking {code} cancelled.", after.Text);
        Assert.Equal("Cancelled", after.Html.QuerySelector(".booking-item .booking-status")!.TextContent.Trim());
        Assert.Null(after.Html.QuerySelector(".day-sum"));
    }

    [Fact]
    public async Task The_staff_home_counts_the_bookings_of_today()
    {
        var employee = await site.OpenAsWaiter();
        Assert.Contains("Nobody has booked for today yet.", (await employee.Get("/staff")).Text);

        await using var scope = site.Services.CreateAsyncScope();
        var hours = scope.ServiceProvider.GetRequiredService<ISiteContent>().Current.Hours;
        var now = DateTimeOffset.UtcNow;
        var (from, to) = BookingTimes.Window(hours, BookingTimes.DayOf(hours, now));

        // They start no more than 20 minutes before now, so neither has cancelled itself as a no-show, whatever the time of day.
        var first = now.AddMinutes(-20) > from ? now.AddMinutes(-20) : from;
        await Insert(Site.Customer, first, 60, 3, [Table(6)]);
        await Insert(Site.Customer, first.AddMinutes(10), 60, 4, [Table(10)]);
        await Insert(Site.Customer, to, 60, 5, [Table(11)]);
        var cancelled = await Insert(Site.Customer, from.AddHours(15), 60, 5, [Table(12)]);
        await site.Db(db => db.Bookings.Where(b => b.Code == cancelled).ExecuteUpdateAsync(set => set.SetProperty(b => b.CancelledAt, DateTimeOffset.UtcNow)));

        var band = (await employee.Get("/staff")).Html.QuerySelector(".today-bookings")!;
        Assert.Contains("2 bookings for 7 people", band.TextContent);
        Assert.Equal("/bookings", band.QuerySelector("a")!.GetAttribute("href"));
    }

    [Fact]
    public async Task A_place_with_bookings_coming_up_keeps_its_seats_and_stays_on_the_floor()
    {
        var customer = await site.OpenAsCustomer();
        var code = Code(await customer.Press(Floor(guests: 3, pick: [Table(6)]), "Book this table"));
        var admin = await site.OpenAsOwner();
        var id = Table(6);

        var removed = await admin.Press($"/site/tables?place={id}", "Remove");
        Assert.Contains("It has bookings coming up. Cancel them first, or wait until they're over.", (await admin.Get(removed.Location!)).Text);
        var smaller = await admin.Send($"/site/tables?place={id}", $"/site/tables/{id}/edit", ("Number", "6"), ("Seats", "2"));
        Assert.Equal(["It has bookings coming up, so it can't lose seats until they're over."], smaller.Errors);
        Assert.Equal((3, (DateTimeOffset?)null), await Place(id));

        Assert.Equal(302, (await admin.Send($"/site/tables?place={id}", $"/site/tables/{id}/edit", ("Number", "6"), ("Seats", "4"))).Code);
        Assert.Equal((4, (DateTimeOffset?)null), await Place(id));

        // Cancelled and past bookings hold nothing, and an old booking still names the table.
        var old = await Insert(Site.Customer, DateTimeOffset.UtcNow.AddDays(-2), 120, 2, [id]);
        await customer.Press($"/bookings/{code}", "Cancel booking");
        var gone = await admin.Press($"/site/tables?place={id}", "Remove");
        Assert.Contains("Table 6 removed.", (await admin.Get(gone.Location!)).Text);
        Assert.NotNull((await Place(id)).RemovedAt);
        Assert.Equal("Table 6", (await customer.Get($"/bookings/{old}")).Heading);
    }

    [Fact]
    public async Task Choices_the_page_never_offers_are_refused_and_the_note_stays()
    {
        var customer = await site.OpenAsCustomer();
        const string note = "A birthday, with a cake.";
        const string gone = "That time can't be booked anymore. Pick another one.";
        var longNote = new string('x', Booking.MaxNoteLength + 1);
        (string Day, int Time, int Length, int Guests, int[] Pick, string Note, string Problem)[] refused =
        [
            (Iso(BookingDay), SevenPm, 45, 2, [Table(1)], note, "A booking lasts an hour or more, in half hours."),
            (Iso(BookingDay), SevenPm, 24 * 60 + 30, 2, [Table(1)], note, "A booking lasts an hour or more, in half hours."),
            (Iso(BookingDay), SevenPm, 24 * 60, 2, [Table(1)], note, gone),
            (Iso(BookingDay), SevenPm + 15, 120, 2, [Table(1)], note, gone),
            (Iso(BookingDay), 25 * 60, 240, 2, [Table(1)], note, gone),
            (Iso(_today.AddDays(-1)), SevenPm, 120, 2, [Table(1)], note, gone),
            (Iso(_today.AddDays(BookingTimes.DaysAhead)), SevenPm, 120, 2, [Table(1)], note, gone),
            (Iso(BookingDay), SevenPm, 120, 0, [Table(1)], note, "A booking is for 1 person up to as many as all our family rooms seat. For more, call us."),
            (Iso(BookingDay), SevenPm, 120, 21, [Table(1)], note, "A booking is for 1 person up to as many as all our family rooms seat. For more, call us."),
            (Iso(BookingDay), SevenPm, 120, 2, [Table(1)], longNote, "Keep the note to 300 characters or fewer."),
            (Iso(BookingDay), SevenPm, 120, 2, [], note, "Pick a table or room first."),
            (Iso(BookingDay), SevenPm, 120, 2, [999_999], note, "That table isn't on the floor anymore. Pick another one."),
            (Iso(BookingDay), SevenPm, 120, 4, [Table(1)], note, "That place is too small for your group.")
        ];

        foreach (var (day, time, length, guests, pick, typed, problem) in refused)
        {
            var page = await Send(customer, time, length, guests, pick, typed, day);
            Assert.Equal((200, problem), (page.Code, Problem(page)));
        }

        Assert.Equal(0, await site.Db(db => db.Bookings.CountAsync()));
        var kept = await Send(customer, SevenPm, 120, 2, [Table(1)], longNote);
        Assert.Equal(longNote, kept.Html.QuerySelector("#Note")!.TextContent);

        var booked = await Send(customer, SevenPm, 120, 2, [Table(1)], "  Window seat, please.  \n\n\n\n  We'll be late.  ");
        Assert.Equal("Window seat, please.\n\nWe'll be late.", (await Saved(Code(booked))).Note);
        Assert.Contains("We'll be late.", (await customer.Get(booked.Location!)).Html.QuerySelector(".ticket--page .lines")!.TextContent);
    }

    [Fact]
    public async Task Only_customers_book()
    {
        (string, string)[] form = [("Day", Iso(BookingDay)), ("Time", $"{SevenPm}"), ("Length", "120"), ("Guests", "2"), ("Pick", $"{Table(1)}")];
        var employee = await site.OpenAsWaiter();

        Assert.StartsWith("/account/sign-in", (await site.Open().Send("/book", "/book", form)).Location);
        Assert.StartsWith("/account/denied", (await employee.Send("/book", "/book", form)).Location);
        Assert.StartsWith("/account/denied", (await (await site.OpenAsOwner()).Send("/book", "/book", form)).Location);
        Assert.Equal(0, await site.Db(db => db.Bookings.CountAsync()));

        var page = await employee.Get(Floor(pick: [Table(1)]));
        Assert.Contains("Staff accounts can't book.", page.Text);
        Assert.Null(page.Html.QuerySelector("#ticket form"));
    }

    [Fact]
    public async Task The_booking_pages_are_all_in_Arabic()
    {
        var customer = await site.OpenAsCustomer();
        await customer.Send("/", "/language", ("language", "ar"), ("returnUrl", "/"));
        var booked = await customer.Press(Floor(pick: [Table(1)]), "احجز");
        var code = Code(booked);

        Assert.Empty(LanguageTests.EnglishOn(await customer.Get(booked.Location!), code));
        Assert.Empty(LanguageTests.EnglishOn(await customer.Get("/account/bookings"), code));
        Assert.Empty(LanguageTests.EnglishOn(await customer.Get(Floor(pick: [Table(2)]))));
        Assert.Equal("٢", Guests(await customer.Get(Floor(pick: [Table(2)]))));
        Assert.Empty(LanguageTests.EnglishOn(await customer.Get(Floor(guests: 14, pick: [Room(2)]))));
        Assert.Empty(LanguageTests.EnglishOn(await Send(customer, SevenPm, 120, 2, [Table(1)])));

        var rooms = await Insert(Site.Owner, CairoTime.At(BookingDay, SevenPm), 120, 20, [Room(1), Room(2)]);
        Assert.Empty(LanguageTests.EnglishOn(await customer.Get(Floor(guests: 9, pick: [Table(10)]))));

        var admin = await site.OpenAsOwner();
        await admin.Send("/", "/language", ("language", "ar"), ("returnUrl", "/"));
        Assert.Empty(LanguageTests.EnglishOn(await admin.Get($"/bookings?day={Iso(BookingDay)}"), code, rooms));
        Assert.Empty(LanguageTests.EnglishOn(await admin.Get($"/bookings/{code}"), code));
        Assert.Empty(LanguageTests.EnglishOn(await admin.Get("/staff")));
        Assert.Empty(LanguageTests.EnglishOn(await admin.Get(Floor(pick: [Table(2)]))));
        var nobody = await Insert(Site.Customer, DateTimeOffset.UtcNow.AddMinutes(-40), 120, 2, [Table(5)]);
        Assert.Empty(LanguageTests.EnglishOn(await admin.Get($"/bookings/{nobody}"), nobody));

        var cancelled = await admin.Press($"/bookings/{code}", "الضيف طلب");
        Assert.Empty(LanguageTests.EnglishOn(await admin.Get(cancelled.Location!), code));
    }

    [Fact]
    public async Task A_customer_downloads_a_ticket_with_the_code_the_staff_scan()
    {
        var customer = await NewCustomer();
        var code = Code(await Send(customer, SevenPm, 90, 2, [Table(1)], note: "By the window, please"));

        // The square code opens this booking on the site.
        var html = await (await customer.Download($"/bookings/{code}")).Content.ReadAsStringAsync();
        Assert.Contains(BookingQr.Svg($"https://nilespice.test/bookings/{code}"), html);
        var page = await customer.Get($"/bookings/{code}");
        Assert.Equal("A code to scan at the door", page.Html.QuerySelector(".ticket__qr[role=img]")!.GetAttribute("aria-label"));
        Assert.Contains("Show this ticket at the door.", page.Text);
        Assert.Equal("Download the ticket (PDF)", page.Html.QuerySelector($"a[href='/bookings/{code}/ticket']")!.TextContent.Trim());

        using var response = await customer.Download($"/bookings/{code}/ticket");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal($"ticket-{code}.pdf", response.Content.Headers.ContentDisposition!.FileName);
        var ticket = Ticket(await response.Content.ReadAsByteArrayAsync());
        Assert.Equal(($"Booking {code}", 1), (ticket.Title, ticket.Pages));
        Assert.All(
            ["Nile & Spice", "Table 1", "2 seats", LongDate(BookingDay), "7:00 PM to 8:30 PM", "1½ hours", "2 people", "Test Person",
             "By the window, please", "Booking number", code, "Show this ticket at the door."],
            words => Assert.Contains(Squash(words), ticket.Text));
        Assert.DoesNotContain(Squash("Coming up"), ticket.Text);
    }

    [Fact]
    public async Task Only_its_customer_and_the_staff_get_its_ticket_and_a_cancelled_one_says_so()
    {
        var customer = await NewCustomer();
        var code = Code(await Send(customer, SevenPm, 120, 2, [Table(1)]));
        var path = $"/bookings/{code}/ticket";

        Assert.StartsWith("/account/sign-in?returnUrl=", (await site.Open().Get(path)).Location);
        Assert.Equal(HttpStatusCode.NotFound, (await (await NewCustomer()).Download(path)).StatusCode);
        foreach (var staff in new[] { await site.OpenAsWaiter(), await site.OpenAsOwner() })
        {
            Assert.Equal($"Booking {code}", Ticket(await (await staff.Download(path)).Content.ReadAsByteArrayAsync()).Title);
        }

        await customer.Press($"/bookings/{code}", "Cancel booking");
        var page = await customer.Get($"/bookings/{code}");
        Assert.Null(page.Html.QuerySelector(".ticket__qr"));
        Assert.Null(page.Html.QuerySelector($"a[href='{path}']"));
        Assert.DoesNotContain("Show this ticket at the door.", page.Text);
        Assert.Contains("Cancelled", Ticket(await (await customer.Download(path)).Content.ReadAsByteArrayAsync()).Text);
    }

    [Fact]
    public async Task Staff_let_the_guests_in_from_an_hour_before_and_then_nobody_cancels()
    {
        var customer = await NewCustomer();
        var email = _newPeople[^1];
        var before = DateTimeOffset.UtcNow;
        var soon = await Insert(email, before.AddMinutes(30), 120, 2, [Table(1)]);
        var later = await Insert(email, before.AddHours(3), 60, 2, [Table(2)]);

        var employee = await site.OpenAsWaiter();
        var day = (await employee.Get($"/bookings/{soon}")).Html.QuerySelector("a.back")!.GetAttribute("href")!;
        var arrived = await employee.Press(day, $"Mark arrived {soon}");
        Assert.Equal(day, arrived.Location);
        var listed = await employee.Get(arrived.Location!);
        Assert.Contains($"Booking {soon}: the guests are in.", listed.Text);
        Assert.DoesNotContain(listed.Html.QuerySelectorAll("button"), b => b.TextContent.Contains("Mark arrived"));
        Assert.InRange((await Saved(soon)).ArrivedAt!.Value, before, DateTimeOffset.UtcNow);
        Assert.Equal([$"MarkArrived ok Table 1 ({soon})"], await History(ActivityKind.MarkArrived));

        var seen = await employee.Get($"/bookings/{soon}");
        Assert.Equal("Arrived", Status(seen));
        Assert.Null(seen.Html.QuerySelector(".ticket--page form"));
        var again = await employee.Send($"/bookings/{later}", $"/bookings/{soon}/arrived");
        Assert.Contains("The guests are already in.", (await employee.Get(again.Location!)).Text);

        // More than an hour early, the page offers no button and a press from an old page is refused.
        var early = await employee.Get($"/bookings/{later}");
        Assert.DoesNotContain(early.Html.QuerySelectorAll("button"), b => b.TextContent.Contains("Mark arrived"));
        var refused = await employee.Send($"/bookings/{later}", $"/bookings/{later}/arrived");
        Assert.Contains("It's too early. Guests can come in from an hour before their time.", (await employee.Get(refused.Location!)).Text);

        // Customers can't let themselves in.
        Assert.StartsWith("/account/denied", (await customer.Send($"/bookings/{later}", $"/bookings/{later}/arrived")).Location);
        Assert.Null((await Saved(later)).ArrivedAt);

        // Once the guests are in, the booking stays, even for an admin.
        var mine = await customer.Get($"/bookings/{soon}");
        Assert.Equal("Arrived", Status(mine));
        Assert.Null(mine.Html.QuerySelector(".ticket--page form"));
        var admin = await site.OpenAsOwner();
        foreach (var browser in new[] { customer, admin })
        {
            var cancel = await browser.Send($"/bookings/{soon}", $"/bookings/{soon}/cancel");
            Assert.Contains("It's too late to cancel that booking.", (await browser.Get(cancel.Location!)).Text);
        }
        Assert.Null((await Saved(soon)).CancelledAt);
    }

    [Fact]
    public async Task A_booking_nobody_came_to_cancels_itself_half_an_hour_in_and_frees_its_table()
    {
        var now = DateTimeOffset.UtcNow;
        var gone = await Insert(Site.Customer, now.AddMinutes(-31), 120, 2, [Table(1)]);
        var waiting = await Insert(Site.Customer, now.AddMinutes(-20), 120, 2, [Table(2)]);

        var waiter = await site.OpenAsWaiter();
        var seen = await waiter.Get($"/bookings/{gone}");
        Assert.Equal("Nobody came", Status(seen));
        Assert.Null(seen.Html.QuerySelector(".ticket--page form"));
        Assert.Null(seen.Html.QuerySelector(".ticket__late"));
        var refused = await waiter.Send($"/bookings/{gone}", $"/bookings/{gone}/arrived");
        Assert.Contains("Nobody came by half an hour after the time, so the booking cancelled itself.", (await waiter.Get(refused.Location!)).Text);
        var owner = await site.OpenAsOwner();
        var cancel = await owner.Send($"/bookings/{gone}", $"/bookings/{gone}/cancel");
        Assert.Contains("That booking was already cancelled.", (await owner.Get(cancel.Location!)).Text);
        var saved = await Saved(gone);
        Assert.Null(saved.ArrivedAt);
        Assert.Null(saved.CancelledAt);

        // Twenty minutes in, the guests can still come, and coming late doesn't move the end.
        Assert.Equal("Going on now", Status(await waiter.Get($"/bookings/{waiting}")));
        await waiter.Send($"/bookings/{waiting}", $"/bookings/{waiting}/arrived");
        var arrived = await Saved(waiting);
        Assert.NotNull(arrived.ArrivedAt);
        Assert.Equal(arrived.StartsAt.AddMinutes(120), arrived.EndsAt);

        // The table such a booking held is free again, while one the guests may still come to stays booked.
        var until = CairoTime.At(BookingDay, SevenPm + 120);
        foreach (var (late, table) in new[] { (31, 3), (20, 4) })
        {
            var start = now.AddMinutes(-late);
            await Insert(Site.Owner, start, (int)(until - start).TotalMinutes, 2, [Table(table)]);
        }
        var states = States(await site.Open().Get(Floor()));
        Assert.Equal(["free for you"], Tables(states, 3));
        Assert.Equal(["booked, free from 9:00 PM"], Tables(states, 4));
    }

    [Fact]
    public async Task The_booking_page_and_the_ticket_say_a_booking_cancels_itself_if_nobody_comes()
    {
        const string rule = "If nobody has come by 7:30 PM, half an hour after the start, the booking is cancelled by itself. "
            + "Coming late doesn't make it longer: it still ends at 9:00 PM.";
        var customer = await NewCustomer();
        var page = await customer.Get(Floor(pick: [Table(1)]));
        Assert.Equal(rule, page.Html.QuerySelector("#ticket .ticket__late")!.TextContent.Trim());

        var booked = await customer.Press(Floor(pick: [Table(1)]), "Book this table");
        Assert.Equal(rule, (await customer.Get(booked.Location!)).Html.QuerySelector(".ticket__late")!.TextContent.Trim());
        using var response = await customer.Download($"/bookings/{Code(booked)}/ticket");
        var ticket = Ticket(await response.Content.ReadAsByteArrayAsync());
        Assert.Equal(1, ticket.Pages);
        Assert.Contains(Squash(rule), ticket.Text);
    }

    [Fact]
    public async Task The_ticket_comes_in_Arabic_too()
    {
        var customer = await NewCustomer();
        await customer.Send("/", "/language", ("language", "ar"), ("returnUrl", "/"));
        var code = Code(await Send(customer, SevenPm, 120, 2, [Table(1)], note: "By the window, please."));

        var page = await customer.Get($"/bookings/{code}");
        Assert.Equal("نزّل التذكرة", page.Html.QuerySelector($"a[href='/bookings/{code}/ticket']")!.TextContent.Trim());
        Assert.Empty(LanguageTests.EnglishOn(page, code, "By the window, please."));

        var ticket = Ticket(await (await customer.Download($"/bookings/{code}/ticket")).Content.ReadAsByteArrayAsync());
        Assert.Equal(($"حجز {code}", 1), (ticket.Title, ticket.Pages));
        Assert.Contains(code, ticket.Text);

        // English and phone numbers keep reading left to right among the Arabic.
        Assert.Contains(Squash("By the window, please."), ticket.Text);
        Assert.Contains(Squash("(+20) 1127536866"), ticket.Text);
    }

    [Fact]
    public async Task Each_ticket_takes_the_letters_of_its_language()
    {
        var admin = await site.OpenAsOwner();
        await admin.Fill("/site/look", ("EnglishTitleFont", "Fraunces"), ("EnglishTextFont", "Lora"));
        try
        {
            var customer = await NewCustomer();
            var path = $"/bookings/{Code(await Send(customer, SevenPm, 120, 2, [Table(1)], note: "جنب الشباك"))}/ticket";

            // Lora has no Arabic letters, so the note takes the Arabic pages' ones.
            Assert.Equal(["Fraunces", "Lora", "Mada"], Fonts(await (await customer.Download(path)).Content.ReadAsByteArrayAsync()));

            await customer.Send("/", "/language", ("language", "ar"), ("returnUrl", "/"));
            Assert.Equal(["Mada", "Rakkas"], Fonts(await (await customer.Download(path)).Content.ReadAsByteArrayAsync()));
        }
        finally
        {
            await admin.Send("/site", "/site/reset", ("part", nameof(SitePart.Look)));
        }
    }

    /// <summary>The families the ticket's letters are drawn in, without the subset tag and the weight.</summary>
    private static string[] Fonts(byte[] pdf)
    {
        using var document = PdfDocument.Open(pdf);
        return [.. document.GetPages().SelectMany(p => p.Letters).Select(l => l.FontName!.Split('+')[^1].Split('-')[0]).Distinct().Order()];
    }

    private static (string? Title, int Pages, string Text) Ticket(byte[] pdf)
    {
        Assert.Equal("%PDF-"u8.ToArray(), pdf[..5]);
        using var document = PdfDocument.Open(pdf);
        var letters = document.GetPages().SelectMany(p => p.Letters).Select(l => l.Value);
        return (document.Information.Title, document.NumberOfPages, Squash(string.Concat(letters)));
    }

    /// <summary>The PDF keeps letters, not the spaces between words.</summary>
    private static string Squash(string text) => string.Concat(text.Where(c => !char.IsWhiteSpace(c)));

    private string Floor(int guests = 2, int time = SevenPm, int length = 120, int[]? pick = null) =>
        $"/book?day={Iso(BookingDay)}&time={time}&length={length}&guests={guests}{string.Concat((pick ?? []).Select(id => $"&pick={id}"))}";

    /// <summary>Sends the booking form straight, the way a page left open, or one with its address changed by hand, would.</summary>
    private Task<Page> Send(Browser customer, int time, int length, int guests, int[] pick, string note = "", string? day = null) =>
        customer.Send("/book", "/book",
        [
            ("Day", day ?? Iso(BookingDay)), ("Time", $"{time}"), ("Length", $"{length}"),
            ("Guests", $"{guests}"), ("Note", note), .. pick.Select(id => ("Pick", $"{id}"))
        ]);

    private static string Code(Page booked)
    {
        Assert.True(booked.Location is { } at && BookingNumber().IsMatch(at), $"Not booked: {booked.Code} {booked.Location} {Problem(booked)}");
        return booked.Location!["/bookings/".Length..];
    }

    /// <summary>What each place on the floor tells people who can't see the colours, by its name.</summary>
    private static Dictionary<string, string> States(Page page) => page.Html.QuerySelectorAll(".floor__map .tb[aria-label]")
        .Select(e => e.GetAttribute("aria-label")!.Split(", ", 3))
        .ToDictionary(parts => parts[0], parts => parts[2]);

    private static string[] Tables(Dictionary<string, string> states, params int[] numbers) =>
        [.. numbers.Select(n => states[$"Table {n}"]).Distinct()];

    private static string[] Rooms(Dictionary<string, string> states) => [states["Family room 1"], states["Family room 2"]];

    private static string? Problem(Page page) => page.Html.QuerySelector(".ticket__problem")?.TextContent.Trim();

    private static string Status(Page page) => page.Html.QuerySelector(".booking-status")!.TextContent.Trim();

    private static string Guests(Page page) => page.Html.QuerySelector("#guests")!.GetAttribute("value")!;

    private static string ChosenTime(Page page) => page.Html.QuerySelector("#when a.chip[aria-current=true][data-key^=time]")!.TextContent.Trim();

    private async Task<int> ClosingTime(DateOnly day)
    {
        await using var scope = site.Services.CreateAsyncScope();
        return scope.ServiceProvider.GetRequiredService<ISiteContent>().Current.Hours.On(day.DayOfWeek).ClosesAt;
    }

    private static string Iso(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string LongDate(DateOnly day) => $"{day.DayOfWeek}, {day.ToString("d MMMM yyyy", CultureInfo.InvariantCulture)}";

    private int Table(int number) => _floor.Single(p => p.Kind == PlaceKind.Table && p.Number == number).Id;

    private int Room(int number) => _floor.Single(p => p.Kind == PlaceKind.Room && p.Number == number).Id;

    private async Task<Browser> NewCustomer(string domain = "example.test")
    {
        var email = $"{Guid.NewGuid():N}@{domain}";
        _newPeople.Add(email);
        var browser = site.Open();
        await browser.Register(email);
        return browser;
    }

    private Task<Guid> UserId(string email) => site.Db(db => db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync());

    private static string[] CancelButtons(Page page) =>
        [.. page.Html.QuerySelectorAll("main form[action$='/cancel'] button").Select(b => b.TextContent.Trim())];

    /// <summary>Which cancellation email the booking owes its guest.</summary>
    private Task<BookingEmailKind> Cancellation(string code) => site.Db(db => db.Set<BookingEmail>()
        .Where(e => e.Booking.Code == code && (e.Kind == BookingEmailKind.CancelledAsAsked || e.Kind == BookingEmailKind.CancelledByRestaurant))
        .Select(e => e.Kind).SingleAsync());

    private Task<Booking> Saved(string code) => site.Db(db => db.Bookings.AsNoTracking().Include(b => b.Places).SingleAsync(b => b.Code == code));

    private async Task<(int Seats, DateTimeOffset? RemovedAt)> Place(int id)
    {
        var place = await site.Db(db => db.Places.AsNoTracking().SingleAsync(p => p.Id == id));
        return (place.Seats, place.RemovedAt);
    }

    /// <summary>A booking made straight in the database, for times the page wouldn't offer anymore.</summary>
    private async Task<string> Insert(string email, DateTimeOffset startsAt, int minutes, int guests, int[] places)
    {
        var code = Booking.NewCode();
        var userId = await UserId(email);
        await site.Db(db =>
        {
            db.Bookings.Add(Booking.Create(code, userId, startsAt, startsAt.AddMinutes(minutes), guests, null, places, DateTimeOffset.UtcNow).Value);
            return db.SaveChangesAsync();
        });
        return code;
    }

    [GeneratedRegex("^/bookings/[A-HJ-NP-Z2-9]{8}$")]
    private static partial Regex BookingNumber();

    /// <summary>What this test did that worked, as the history tells it.</summary>
    private Task<string[]> History(ActivityKind kind) => site.Db(async db =>
        (await db.Activities.AsNoTracking().Where(a => a.Id > _historyBefore && a.Kind == kind && a.Succeeded).OrderBy(a => a.Id).ToListAsync())
        .Select(a => $"{a.Kind} ok {a.Subject}").ToArray());
}
