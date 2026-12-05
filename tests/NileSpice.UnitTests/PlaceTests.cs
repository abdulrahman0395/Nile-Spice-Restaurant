using NileSpice.Domain.Bookings;

namespace NileSpice.UnitTests;

public class PlaceTests
{
    public static TheoryData<PlaceKind, int> EverySize()
    {
        var sizes = new TheoryData<PlaceKind, int>();
        foreach (var kind in new[] { PlaceKind.Table, PlaceKind.Room })
        {
            var (min, max) = Place.SeatsFor(kind);
            for (var seats = min; seats <= max; seats++) sizes.Add(kind, seats);
        }

        return sizes;
    }

    [Theory]
    [MemberData(nameof(EverySize))]
    public void Every_seat_has_a_chair_and_everything_fits_in_the_space_the_place_takes(PlaceKind kind, int seats)
    {
        var shape = PlaceShape.Of(kind, seats);

        Assert.Equal(seats, shape.Chairs.Count);
        Assert.Equal(seats, shape.Chairs.Distinct().Count());
        Assert.All(shape.Chairs, chair =>
        {
            Assert.InRange(Math.Abs(chair.X) + PlaceShape.ChairRadius, 0, shape.HalfWidth);
            Assert.InRange(Math.Abs(chair.Y) + PlaceShape.ChairRadius, 0, shape.HalfHeight);
        });
        Assert.InRange(shape.TableWidth / 2, 1, shape.HalfWidth);
        Assert.InRange(Math.Abs(shape.TableY) + shape.TableHeight / 2, 1, shape.HalfHeight);

        // No two chairs touch
        Assert.All(shape.Chairs, a => Assert.All(shape.Chairs.Where(b => b != a),
            b => Assert.True(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2) >= Math.Pow(2 * PlaceShape.ChairRadius, 2), $"{a} and {b}")));
    }

    [Fact]
    public void Small_tables_are_round_and_the_rest_are_long()
    {
        Assert.Equal([true, true, true, false, false], new[] { 2, 3, 4, 5, 10 }.Select(seats => PlaceShape.Of(PlaceKind.Table, seats).Round));
        Assert.False(PlaceShape.Of(PlaceKind.Room, 4).Round);
        Assert.Equal([(-42, 0), (42, 0)], PlaceShape.Of(PlaceKind.Table, 2).Chairs);
        Assert.True(PlaceShape.Of(PlaceKind.Table, 10).TableWidth > PlaceShape.Of(PlaceKind.Table, 6).TableWidth);
        Assert.True(PlaceShape.Of(PlaceKind.Room, 20).HalfWidth > PlaceShape.Of(PlaceKind.Room, 12).HalfWidth);
    }

    [Fact]
    public void Places_stay_inside_the_walls()
    {
        var shape = PlaceShape.Of(PlaceKind.Table, 2);

        Assert.Equal((500, 400), FloorPlan.Keep(shape, 500, 400));
        Assert.Equal((FloorPlan.Left + shape.HalfWidth, FloorPlan.Top + shape.HalfHeight), FloorPlan.Keep(shape, -50, 0));
        Assert.Equal((FloorPlan.Right - shape.HalfWidth, FloorPlan.Bottom - shape.HalfHeight), FloorPlan.Keep(shape, 5000, 5000));

        var table = Place.Create(PlaceKind.Table, 1, 2, -50, 9999).Value;
        Assert.Equal(FloorPlan.Keep(shape, -50, 9999), (table.X, table.Y));
        table.MoveTo(9999, -1);
        Assert.Equal(FloorPlan.Keep(shape, 9999, -1), (table.X, table.Y));
    }

    [Fact]
    public void A_place_that_grows_against_a_wall_moves_in()
    {
        var table = Place.Create(PlaceKind.Table, 1, 2, 0, 0).Value;
        Assert.Equal((80, 144), (table.X, table.Y));

        Assert.True(table.Change(1, 10).IsSuccess);

        Assert.Equal((FloorPlan.Left + table.Shape.HalfWidth, FloorPlan.Top + table.Shape.HalfHeight), (table.X, table.Y));
        Assert.Equal((1, 10), (table.Number, table.Seats));
    }

    [Theory]
    [InlineData(PlaceKind.Table, 0, 2, "place.number.out-of-range")]
    [InlineData(PlaceKind.Table, 100, 2, "place.number.out-of-range")]
    [InlineData(PlaceKind.Table, 1, 1, "place.table-seats.out-of-range")]
    [InlineData(PlaceKind.Table, 1, 11, "place.table-seats.out-of-range")]
    [InlineData(PlaceKind.Room, 1, 3, "place.room-seats.out-of-range")]
    [InlineData(PlaceKind.Room, 1, 21, "place.room-seats.out-of-range")]
    [InlineData(PlaceKind.Room, 0, 21, "place.number.out-of-range place.room-seats.out-of-range")]
    public void Numbers_and_seats_have_limits(PlaceKind kind, int number, int seats, string codes)
    {
        Assert.Equal(codes, string.Join(' ', Place.Create(kind, number, seats, 500, 400).Errors.Select(e => e.Code)));

        var place = Place.Create(kind, 1, Place.SeatsFor(kind).Min, 500, 400).Value;
        Assert.Equal(codes, string.Join(' ', place.Change(number, seats).Errors.Select(e => e.Code)));
        Assert.Equal((1, Place.SeatsFor(kind).Min), (place.Number, place.Seats));
    }

    [Theory]
    [InlineData(PlaceKind.Table, 1, 2)]
    [InlineData(PlaceKind.Table, 99, 10)]
    [InlineData(PlaceKind.Room, 1, 4)]
    [InlineData(PlaceKind.Room, 99, 20)]
    public void The_limits_themselves_are_fine(PlaceKind kind, int number, int seats) =>
        Assert.True(Place.Create(kind, number, seats, 500, 400).IsSuccess);

    [Fact]
    public void A_new_place_goes_in_the_first_empty_spot()
    {
        var small = PlaceShape.Of(PlaceKind.Table, 2);
        var first = FloorPlan.SpotFor(small, []);
        Assert.Equal((FloorPlan.Left + small.HalfWidth, FloorPlan.Top + small.HalfHeight, true), first);

        var next = FloorPlan.SpotFor(small, [(small, first.X, first.Y)]);
        Assert.True(next.Empty);
        Assert.Equal(first.Y, next.Y);
        Assert.False(PlaceShape.Overlap(small, first.X, first.Y, small, next.X, next.Y, 7));
        Assert.True(PlaceShape.Overlap(small, first.X, first.Y, small, next.X - 10, next.Y, 7));

        // Four big rooms fill the floor but for a strip across the middle, and a room is too tall for the strip.
        // It goes over the strip, against the wall, where it covers the least.
        var big = PlaceShape.Of(PlaceKind.Room, 20);
        (PlaceShape, int, int)[] full = [(big, 266, 223), (big, 734, 223), (big, 266, 565), (big, 734, 565)];
        Assert.Equal((FloorPlan.Left + 150, 293, false), FloorPlan.SpotFor(PlaceShape.Of(PlaceKind.Room, 4), full));
    }

    [Fact]
    public void A_removed_place_keeps_the_time_it_was_first_removed()
    {
        var place = Place.Create(PlaceKind.Room, 1, 8, 500, 400).Value;
        var first = new DateTimeOffset(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);

        place.Remove(first);
        place.Remove(first.AddDays(1));

        Assert.Equal(first, place.RemovedAt);
    }

    [Fact]
    public void Only_another_place_of_the_same_kind_takes_a_number()
    {
        var table = Place.Create(PlaceKind.Table, 1, 2, 500, 400).Value;
        var room = Place.Create(PlaceKind.Room, 2, 8, 500, 400).Value;
        Place[] all = [table, room];

        Assert.True(Place.NumberTaken(all, PlaceKind.Table, 1));
        Assert.False(Place.NumberTaken(all, PlaceKind.Table, 1, except: table));
        Assert.False(Place.NumberTaken(all, PlaceKind.Table, 2));
        Assert.True(Place.NumberTaken(all, PlaceKind.Room, 2));
    }
}
