namespace NileSpice.Domain.Bookings;

/// <summary>
/// How big a table or room is on the floor plan, and where its chairs go. Everything is measured from
/// the middle of the place, in the units of <see cref="FloorPlan"/>. Tables for up to four are round;
/// bigger tables and the tables in rooms are long.
/// </summary>
public sealed record PlaceShape
{
    public const int ChairRadius = 12;
    private const int LongTableHeight = 66;
    private const int RoomTableHeight = 70;

    private PlaceShape(bool round, int tableWidth, int tableHeight, int halfWidth, int halfHeight, int tableY, IReadOnlyList<(int X, int Y)> chairs)
    {
        Round = round;
        TableWidth = tableWidth;
        TableHeight = tableHeight;
        HalfWidth = halfWidth;
        HalfHeight = halfHeight;
        TableY = tableY;
        Chairs = chairs;
    }

    public bool Round { get; }

    /// <summary>For a round table, its width is its diameter.</summary>
    public int TableWidth { get; }

    public int TableHeight { get; }

    /// <summary>Half the room the place takes up, chairs and walls included.</summary>
    public int HalfWidth { get; }

    public int HalfHeight { get; }

    /// <summary>The table in a room sits below the room's name; other tables sit in the middle.</summary>
    public int TableY { get; }

    public IReadOnlyList<(int X, int Y)> Chairs { get; }

    public static PlaceShape Of(PlaceKind kind, int seats) => kind == PlaceKind.Room ? RoomFor(seats) : TableFor(seats);

    /// <summary>True when the two places, set at these points, are closer than <paramref name="gap"/>.</summary>
    public static bool Overlap(PlaceShape a, int ax, int ay, PlaceShape b, int bx, int by, int gap = 0) =>
        Math.Abs(ax - bx) < a.HalfWidth + b.HalfWidth + gap && Math.Abs(ay - by) < a.HalfHeight + b.HalfHeight + gap;

    private static PlaceShape TableFor(int seats)
    {
        if (seats <= 4)
        {
            var radius = seats <= 2 ? 26 : 32;
            var away = seats <= 2 ? radius + 16 : radius + 18;
            var start = seats == 2 ? 180 : -90;
            var chairs = Enumerable.Range(0, seats)
                .Select(i => (start + 360.0 * i / seats) * Math.PI / 180)
                .Select(angle => ((int)Math.Round(Math.Cos(angle) * away), (int)Math.Round(Math.Sin(angle) * away)))
                .ToList();
            return new PlaceShape(true, radius * 2, radius * 2, radius + 30, radius + 30, 0, chairs);
        }

        var width = LongTableWidth(seats);
        return new PlaceShape(false, width, LongTableHeight, width / 2 + 32, LongTableHeight / 2 + 30, 0, LongTableChairs(seats, width, LongTableHeight, 0));
    }

    private static PlaceShape RoomFor(int seats)
    {
        const int halfHeight = 135;
        const int tableY = 45;
        var width = LongTableWidth(seats, 36);
        var halfWidth = Math.Max(300, width + 110) / 2;
        return new PlaceShape(false, width, RoomTableHeight, halfWidth, halfHeight, tableY, LongTableChairs(seats, width, RoomTableHeight, tableY));
    }

    // Chairs along both long sides, and one or two at the ends.
    private static int Ends(int seats) => seats % 2 == 1 ? 1 : 2;

    private static int LongTableWidth(int seats, int perChair = 40) => perChair * ((seats - Ends(seats)) / 2) + 50;

    private static List<(int X, int Y)> LongTableChairs(int seats, int width, int height, int tableY)
    {
        var ends = Ends(seats);
        var side = (seats - ends) / 2;
        var chairs = new List<(int X, int Y)>();
        for (var k = 0; k < side; k++)
        {
            var x = (int)Math.Round(-width / 2.0 + width * (k + 0.5) / side);
            chairs.Add((x, tableY - height / 2 - 18));
            chairs.Add((x, tableY + height / 2 + 18));
        }

        chairs.Add((width / 2 + 20, tableY));
        if (ends == 2) chairs.Add((-width / 2 - 20, tableY));
        return chairs;
    }
}
