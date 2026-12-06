using NileSpice.Application.Bookings;
using NileSpice.Domain.Bookings;
using NileSpice.Domain.Common;
using NileSpice.Domain.Restaurant;
using NileSpice.Web.Tickets;

namespace NileSpice.UnitTests;

public class BookingTests
{
    // The floor the restaurant starts with: five tables for 2, four for 3, three for 5, and family rooms for 8 and 12.
    private static readonly BookablePlace[] Places =
    [
        .. Enumerable.Range(1, 5).Select(id => new BookablePlace(id, PlaceKind.Table, 2)),
        .. Enumerable.Range(6, 4).Select(id => new BookablePlace(id, PlaceKind.Table, 3)),
        .. Enumerable.Range(10, 3).Select(id => new BookablePlace(id, PlaceKind.Table, 5)),
        new BookablePlace(13, PlaceKind.Room, 8),
        new BookablePlace(14, PlaceKind.Room, 12)
    ];

    // A Thursday, open 10 AM to 11 PM.
    private static readonly DateOnly Thursday = new(2026, 12, 10);
    private static readonly DateTimeOffset Seven = CairoTime.At(Thursday, 19 * 60);
    private static readonly DateTimeOffset Nine = CairoTime.At(Thursday, 21 * 60);

    private static Floor FloorWith(params int[] bookedFromSevenToNine) =>
        new(Places, [.. bookedFromSevenToNine.Select(id => new BusyPlace(id, Seven, Nine))]);

    private static int[] In(FloorChoice choice, PlaceState state) => [.. choice.States.Where(s => s.Value == state).Select(s => s.Key).Order()];

    private static string[] Codes(Result result) => [.. result.Errors.Select(e => e.Code)];

    [Fact]
    public void A_group_gets_the_smallest_free_places_that_seat_them_all()
    {
        var two = FloorWith().For(2, Seven, Nine);
        Assert.False(two.Combining);
        Assert.Equal([1, 2, 3, 4, 5], In(two, PlaceState.Open));
        Assert.Equal([6, 7, 8, 9, 10, 11, 12, 13, 14], In(two, PlaceState.KeptForBigger));

        var four = FloorWith().For(4, Seven, Nine);
        Assert.Equal([10, 11, 12], In(four, PlaceState.Open));
        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8, 9], In(four, PlaceState.TooSmall));
        Assert.Equal([13, 14], In(four, PlaceState.KeptForBigger));

        var nine = FloorWith().For(9, Seven, Nine);
        Assert.Equal([14], In(nine, PlaceState.Open));
    }

    [Fact]
    public void Bigger_places_open_only_when_every_closer_one_is_taken()
    {
        var floor = FloorWith(1, 2, 3, 4);
        Assert.Equal([5], In(floor.For(2, Seven, Nine), PlaceState.Open));

        floor = FloorWith(1, 2, 3, 4, 5);
        var two = floor.For(2, Seven, Nine);
        Assert.Equal([1, 2, 3, 4, 5], In(two, PlaceState.Taken));
        Assert.Equal([6, 7, 8, 9], In(two, PlaceState.Open));

        // A booking that ends when another starts doesn't get in its way.
        Assert.Equal([1, 2, 3, 4, 5], In(floor.For(2, Nine, Nine.AddHours(2)), PlaceState.Open));
        Assert.Equal([1, 2, 3, 4, 5], In(floor.For(2, Seven.AddHours(-2), Seven), PlaceState.Open));
        Assert.Equal([1, 2, 3, 4, 5], In(floor.For(2, Seven.AddMinutes(-30), Seven.AddMinutes(30)), PlaceState.Taken));
        Assert.Equal([1, 2, 3, 4, 5], In(floor.For(2, Nine.AddMinutes(-30), Nine.AddMinutes(30)), PlaceState.Taken));
    }

    [Fact]
    public void Big_groups_push_tables_together_or_take_several_rooms_only_when_no_single_place_is_free()
    {
        var fourteen = FloorWith().For(14, Seven, Nine);
        Assert.True(fourteen.Combining);
        Assert.True(fourteen.CanBook);
        Assert.Equal(Enumerable.Range(1, 14), In(fourteen, PlaceState.Open));

        // With the big room taken, the small one can't seat fourteen alone, so only tables are left to them.
        var withoutRoom = FloorWith(14).For(14, Seven, Nine);
        Assert.Equal(Enumerable.Range(1, 12), In(withoutRoom, PlaceState.Open));
        Assert.Equal([13], In(withoutRoom, PlaceState.TooSmall));
        Assert.Equal([14], In(withoutRoom, PlaceState.Taken));

        // With every table taken, both rooms are still theirs.
        var roomsOnly = FloorWith([.. Enumerable.Range(1, 12)]).For(14, Seven, Nine);
        Assert.Equal([13, 14], In(roomsOnly, PlaceState.Open));

        // With the big room taken, nine people push tables together, and a taken table still says when it's free.
        var nine = FloorWith(14, 10).For(9, Seven, Nine);
        Assert.True(nine.Combining);
        Assert.Equal([10, 14], In(nine, PlaceState.Taken));
        Assert.Equal([13], In(nine, PlaceState.TooSmall));
        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8, 9, 11, 12], In(nine, PlaceState.Open));
    }

    [Fact]
    public void When_even_every_free_table_together_is_too_small_nothing_can_be_booked()
    {
        var floor = FloorWith(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 13, 14);
        var choice = floor.For(11, Seven, Nine);

        Assert.True(choice.Combining);
        Assert.False(choice.CanBook);
        Assert.Empty(In(choice, PlaceState.Open));
        Assert.Equal(["booking.full"], Codes(floor.Check(choice, [11, 12])));

        // Ten people fit at the two tables for five that are left.
        Assert.True(floor.Check(floor.For(10, Seven, Nine), [11, 12]).IsSuccess);
    }

    [Fact]
    public void The_biggest_group_is_as_many_as_every_family_room_seats()
    {
        Assert.Equal(20, Floor.MaxGuests(Places));

        // Without rooms, every table together. A table bigger than the rooms together still seats its group.
        Assert.Equal(37, Floor.MaxGuests([.. Places.Where(p => p.Kind == PlaceKind.Table)]));
        Assert.Equal(10, Floor.MaxGuests([new BookablePlace(1, PlaceKind.Table, 10), new BookablePlace(2, PlaceKind.Room, 4)]));
        Assert.Equal(1, Floor.MaxGuests([]));

        var floor = FloorWith();
        Assert.True(floor.Check(floor.For(20, Seven, Nine), [13, 14]).IsSuccess);
        Assert.Equal(["booking.guests.out-of-range"], Codes(floor.Check(floor.For(21, Seven, Nine), [.. Enumerable.Range(1, 12)])));
    }

    [Theory]
    [InlineData(new int[0], "booking.place.required")]
    [InlineData(new[] { 99 }, "booking.place.not-found")]
    [InlineData(new[] { 1, 2 }, "booking.place.one-is-enough")]
    [InlineData(new[] { 6 }, "booking.place.kept-for-bigger")]
    [InlineData(new[] { 14 }, "booking.place.kept-for-bigger")]
    [InlineData(new[] { 5 }, "booking.place.taken")]
    [InlineData(new[] { 1 }, null)]
    public void A_couple_books_one_free_table_for_two(int[] pick, string? problem)
    {
        var floor = FloorWith(5);
        Assert.Equal(problem is null ? [] : [problem], Codes(floor.Check(floor.For(2, Seven, Nine), pick)));
    }

    [Fact]
    public void A_group_cannot_book_a_place_too_small_for_them()
    {
        var floor = FloorWith();
        Assert.Equal(["booking.place.too-small"], Codes(floor.Check(floor.For(4, Seven, Nine), [6])));
    }

    [Theory]
    [InlineData(new[] { 10, 11, 12 }, null)]
    [InlineData(new[] { 10, 11, 6, 1 }, null)]
    [InlineData(new[] { 10, 11 }, "booking.place.not-enough-seats")]
    [InlineData(new[] { 10, 11, 6 }, "booking.place.not-enough-seats")]
    [InlineData(new[] { 10, 11, 12, 1 }, "booking.place.spare-table")]
    [InlineData(new[] { 12, 13 }, "booking.place.mixed")]
    [InlineData(new[] { 13, 14 }, null)]
    [InlineData(new[] { 14 }, "booking.place.not-enough-seats")]
    [InlineData(new[] { 10, 11, 12, 3 }, "booking.place.spare-table")]
    public void Fourteen_people_push_together_just_enough_tables_or_take_both_rooms(int[] pick, string? problem)
    {
        var floor = FloorWith();
        Assert.Equal(problem is null ? [] : [problem], Codes(floor.Check(floor.For(14, Seven, Nine), pick)));
    }

    [Fact]
    public void Bookings_start_every_half_hour_and_end_by_closing_time()
    {
        var thursday = new OpeningHours(DayOfWeek.Thursday, true, 10 * 60, 23 * 60);
        var starts = BookingTimes.Starts(thursday, 120);
        Assert.Equal(10 * 60, starts[0]);
        Assert.Equal(21 * 60, starts[^1]);
        Assert.All(starts.Zip(starts.Skip(1)), pair => Assert.Equal(30, pair.Second - pair.First));

        Assert.Equal(22 * 60, BookingTimes.Starts(thursday, 60)[^1]);
        Assert.Equal(19 * 60, BookingTimes.Starts(thursday, 240)[^1]);

        // Opening at a quarter past, the first booking is at half past. After midnight counts on from 1440.
        Assert.Equal(10 * 60 + 30, BookingTimes.Starts(thursday with { OpensAt = 10 * 60 + 15 }, 60)[0]);
        Assert.Equal(25 * 60, BookingTimes.Starts(thursday with { ClosesAt = 26 * 60 }, 60)[^1]);

        Assert.Empty(BookingTimes.Starts(thursday with { IsOpen = false }, 60));
        Assert.Empty(BookingTimes.Starts(thursday with { OpensAt = 22 * 60 }, 90));
        Assert.Equal([22 * 60], BookingTimes.Starts(thursday with { OpensAt = 22 * 60 }, 60));
    }

    [Fact]
    public void A_stay_is_an_hour_or_more_in_half_hours_until_closing_time()
    {
        Assert.All(new[] { 60, 90, 240, 270, 13 * 60, 24 * 60 }, minutes => Assert.True(BookingTimes.IsLength(minutes)));
        Assert.All(new[] { 0, 30, 75, -60, 24 * 60 + 30, int.MaxValue }, minutes => Assert.False(BookingTimes.IsLength(minutes)));

        // Open 10 AM to 11 PM, a stay of 13 hours starts at opening, and a longer one fits nowhere.
        var thursday = new OpeningHours(DayOfWeek.Thursday, true, 10 * 60, 23 * 60);
        Assert.Equal([10 * 60], BookingTimes.Starts(thursday, 13 * 60));
        Assert.Empty(BookingTimes.Starts(thursday, 13 * 60 + 30));
    }

    [Fact]
    public void Customers_book_from_the_day_going_on_now_to_two_weeks_ahead()
    {
        var week = OpeningWeek.Default;

        var noon = CairoTime.At(Thursday, 12 * 60);
        var days = BookingTimes.Days(week, noon);
        Assert.Equal(Thursday, days[0]);
        Assert.Equal(Thursday.AddDays(13), days[^1]);
        Assert.Equal(14, days.Count);
        Assert.Equal(13 * 60, BookingTimes.StartsAfter(week, Thursday, 60, noon.AddMinutes(30))[0]);

        // Half past midnight on Saturday, Friday night is still going on until 2 AM.
        var friday = Thursday.AddDays(1);
        var lateNight = CairoTime.At(friday, 24 * 60 + 30);
        Assert.Equal(friday, BookingTimes.Days(week, lateNight)[0]);
        Assert.Equal([25 * 60], BookingTimes.StartsAfter(week, friday, 60, lateNight));

        // Late on Thursday, nothing is left of it.
        Assert.Equal(friday, BookingTimes.Days(week, CairoTime.At(Thursday, 22 * 60 + 1))[0]);

        // A day the restaurant is closed is left out.
        var closedOnSundays = week with { Days = [.. week.Days.Select(d => d.Day == DayOfWeek.Sunday ? d with { IsOpen = false } : d)] };
        Assert.DoesNotContain(BookingTimes.Days(closedOnSundays, noon), day => day.DayOfWeek == DayOfWeek.Sunday);
    }

    [Fact]
    public void A_day_of_bookings_runs_into_the_next_morning()
    {
        var week = OpeningWeek.Default;
        var friday = Thursday.AddDays(1);

        var (from, to) = BookingTimes.Window(week, friday);
        Assert.Equal(CairoTime.At(friday, 6 * 60), from);
        Assert.Equal(CairoTime.At(friday, 30 * 60), to);
        Assert.Equal(friday, BookingTimes.DayOf(week, CairoTime.At(friday, 25 * 60)));
        Assert.Equal(friday.AddDays(1), BookingTimes.DayOf(week, CairoTime.At(friday, 31 * 60)));

        // A restaurant that opens at 5 AM starts its day then.
        var early = week with { Days = [.. week.Days.Select(d => d with { OpensAt = 5 * 60 })] };
        Assert.Equal(CairoTime.At(friday, 5 * 60), BookingTimes.Window(early, friday).From);
    }

    [Fact]
    public void Times_of_day_are_Cairo_clock_times_even_when_the_clocks_change()
    {
        for (var date = new DateOnly(2026, 1, 1); date.Year < 2028; date = date.AddDays(1))
        {
            Assert.Equal(new TimeOnly(19, 30), TimeOnly.FromDateTime(CairoTime.From(CairoTime.At(date, 19 * 60 + 30)).DateTime));
            Assert.Equal(date.AddDays(1), CairoTime.DateOf(CairoTime.At(date, 25 * 60)));
            Assert.Equal(CairoTime.StartOf(date), CairoTime.At(date, 0));
        }
    }

    [Fact]
    public void A_customer_is_in_one_place_at_a_time_and_books_at_most_three_ahead()
    {
        Booking Booked(DateTimeOffset from) => Booking.Create(Booking.NewCode(), Ids.Of(1), from, from.AddHours(2), 2, null, [1], from.AddDays(-1)).Value;

        Assert.Equal(["booking.overlap"], Codes(Booking.CheckCustomer([Booked(Seven)], Seven.AddHours(1), Nine.AddHours(1))));
        Assert.True(Booking.CheckCustomer([Booked(Seven)], Nine, Nine.AddHours(1)).IsSuccess);
        Assert.True(Booking.CheckCustomer([Booked(Seven), Booked(Seven.AddDays(1))], Seven.AddDays(2), Nine.AddDays(2)).IsSuccess);
        Assert.Equal(["booking.too-many"], Codes(Booking.CheckCustomer(
            [Booked(Seven), Booked(Seven.AddDays(1)), Booked(Seven.AddDays(2))], Seven.AddDays(3), Nine.AddDays(3))));
    }

    [Fact]
    public void A_booking_checks_the_guests_and_tidies_the_note()
    {
        var booking = Booking.Create("ABCDEFGH", Ids.Of(1), Seven, Nine, 4, "  A birthday \r\n\r\n\r\n\r\n cake, please  ", [10, 10, 11], Seven.AddDays(-1)).Value;
        Assert.Equal("A birthday\n\ncake, please", booking.Note);
        Assert.Equal([10, 11], booking.Places.Select(p => p.PlaceId));
        Assert.Null(Booking.Create("ABCDEFGH", Ids.Of(1), Seven, Nine, 4, "   ", [10], Seven).Value.Note);

        Assert.Equal(["booking.guests.out-of-range"], Codes(Booking.Create("ABCDEFGH", Ids.Of(1), Seven, Nine, 0, null, [1], Seven)));
        Assert.True(Booking.Check(20, new string('a', Booking.MaxNoteLength)).IsSuccess);
        Assert.Equal(["booking.note.too-long"], Codes(Booking.Check(20, new string('a', Booking.MaxNoteLength + 1))));
    }

    [Fact]
    public void Booking_numbers_are_eight_letters_and_digits_that_read_out_clearly()
    {
        var codes = Enumerable.Range(0, 500).Select(_ => Booking.NewCode()).ToList();
        Assert.All(codes, code => Assert.Matches("^[A-HJ-NP-Z2-9]{8}$", code));
        Assert.Equal(500, codes.Distinct().Count());
    }

    [Fact]
    public void Customers_cancel_until_it_starts_and_the_staff_until_nobody_came()
    {
        Booking Booked() => Booking.Create("ABCDEFGH", Ids.Of(1), Seven, Nine, 2, null, [1], Seven.AddDays(-1)).Value;

        var booking = Booked();
        Assert.Equal(["booking.cancel.too-late"], Codes(booking.Cancel(Seven, byStaff: false)));
        Assert.True(booking.Cancel(Seven.AddMinutes(-1), byStaff: false).IsSuccess);
        Assert.Equal(Seven.AddMinutes(-1), booking.CancelledAt);
        Assert.Equal(["booking.cancel.already"], Codes(booking.Cancel(Seven.AddMinutes(-1), byStaff: false)));

        // The staff can until half an hour in. Then, with nobody there, it has cancelled itself.
        Assert.True(Booked().Cancel(Seven.AddMinutes(29), byStaff: true).IsSuccess);
        Assert.Equal(["booking.cancel.already"], Codes(Booked().Cancel(Seven.AddMinutes(30), byStaff: true)));
    }

    [Fact]
    public void Staff_let_the_guests_in_once_from_an_hour_before_until_half_an_hour_after()
    {
        Booking Booked() => Booking.Create("ABCDEFGH", Ids.Of(1), Seven, Nine, 2, null, [1], Seven.AddDays(-1)).Value;

        Assert.Equal(["booking.arrive.too-early"], Codes(Booked().MarkArrived(Seven.AddMinutes(-61))));
        Assert.Equal(["booking.arrive.nobody-came"], Codes(Booked().MarkArrived(Seven.AddMinutes(30))));
        Assert.True(Booked().MarkArrived(Seven.AddMinutes(29)).IsSuccess);

        var booking = Booked();
        Assert.True(booking.MarkArrived(Seven.AddMinutes(-60)).IsSuccess);
        Assert.Equal(Seven.AddMinutes(-60), booking.ArrivedAt);
        Assert.Equal(["booking.arrive.already"], Codes(booking.MarkArrived(Seven)));
        Assert.Equal(Seven.AddMinutes(-60), booking.ArrivedAt);

        // Once the guests are in, nobody cancels the booking, not even an admin.
        Assert.Equal(["booking.cancel.too-late"], Codes(booking.Cancel(Seven.AddMinutes(-30), byStaff: false)));
        Assert.Equal(["booking.cancel.too-late"], Codes(booking.Cancel(Seven, byStaff: true)));
        Assert.Null(booking.CancelledAt);

        var cancelled = Booked();
        Assert.True(cancelled.Cancel(Seven.AddHours(-2), byStaff: false).IsSuccess);
        Assert.Equal(["booking.arrive.cancelled"], Codes(cancelled.MarkArrived(Seven)));
        Assert.Null(cancelled.ArrivedAt);
    }

    [Fact]
    public void A_booking_nobody_came_to_cancels_itself_half_an_hour_in_and_coming_late_still_ends_on_time()
    {
        Booking Booked() => Booking.Create("ABCDEFGH", Ids.Of(1), Seven, Nine, 2, null, [1], Seven.AddDays(-1)).Value;

        var booking = Booked();
        Assert.Equal(Seven.AddMinutes(30), booking.NoShowAt);
        Assert.False(booking.NobodyCame(Seven.AddMinutes(29)));
        Assert.True(booking.NobodyCame(Seven.AddMinutes(30)));
        Assert.Null(booking.CancelledAt);

        // Booked from 7 to 9 and in at 7:29: theirs until 9, not later.
        var late = Booked();
        Assert.True(late.MarkArrived(Seven.AddMinutes(29)).IsSuccess);
        Assert.False(late.NobodyCame(Nine.AddMinutes(-1)));
        Assert.Equal(Nine, late.EndsAt);

        var cancelled = Booked();
        Assert.True(cancelled.Cancel(Seven.AddHours(-1), byStaff: false).IsSuccess);
        Assert.False(cancelled.NobodyCame(Nine));
    }

    [Fact]
    public void The_pages_offer_a_button_exactly_when_the_booking_allows_it()
    {
        DateTimeOffset[] moments =
            [Seven.AddMinutes(-61), Seven.AddMinutes(-60), Seven.AddMinutes(-1), Seven, Seven.AddMinutes(29), Seven.AddMinutes(30), Nine.AddMinutes(-1), Nine];
        Func<Booking, Result>[] states = [_ => Result.Success(), b => b.MarkArrived(Seven.AddMinutes(-30)), b => b.Cancel(Seven.AddHours(-2), byStaff: false)];

        foreach (var state in states)
        {
            Booking Booked()
            {
                var booking = Booking.Create("ABCDEFGH", Ids.Of(1), Seven, Nine, 2, null, [1], Seven.AddDays(-1)).Value;
                Assert.True(state(booking).IsSuccess);
                return booking;
            }

            var b = Booked();
            var shown = new BookingDto(b.Code, b.StartsAt, b.EndsAt, b.Guests, b.Note, [], b.CreatedAt, b.CancelledAt, b.ArrivedAt, Ids.Of(1), "Guest", null);
            foreach (var now in moments)
            {
                Assert.Equal(Booked().MarkArrived(now).IsSuccess, shown.CanMarkArrived(now));
                Assert.Equal(Booked().Cancel(now, byStaff: false).IsSuccess, shown.CanCancel(now, byStaff: false));
                Assert.Equal(Booked().Cancel(now, byStaff: true).IsSuccess, shown.CanCancel(now, byStaff: true));
            }
        }
    }

    [Fact]
    public void The_code_on_a_ticket_opens_the_booking_on_the_site()
    {
        Assert.Equal("https://nilespice.example/bookings/ABCDEFGH", BookingQr.Link("https://nilespice.example", "ABCDEFGH"));
        Assert.Equal("https://nilespice.example/bookings/ABCDEFGH", BookingQr.Link("https://nilespice.example/", "ABCDEFGH"));
    }
}
