namespace NileSpice.Domain.Bookings;

/// <summary>
/// The drawing of the restaurant that tables and rooms are placed on. The Nile runs along the top,
/// the windows face it, and the entrance is in the middle of the bottom wall.
/// </summary>
public static class FloorPlan
{
    public const int Width = 1000;
    public const int Height = 735;

    /// <summary>The inside of the walls. Every table and room stays within it.</summary>
    public const int Left = 24, Top = 88, Right = 976, Bottom = 700;

    private const int Step = 10;
    private const int Gap = 8;

    /// <summary>The nearest point to (x, y) where the whole place is inside the walls.</summary>
    public static (int X, int Y) Keep(PlaceShape shape, int x, int y) =>
        (Math.Clamp(x, Left + shape.HalfWidth, Right - shape.HalfWidth), Math.Clamp(y, Top + shape.HalfHeight, Bottom - shape.HalfHeight));

    /// <summary>
    /// The first empty spot for a new place, looking from the windows down and from the left.
    /// With no empty spot left, the spot where it covers the least of the others, and <c>Empty</c> is false.
    /// </summary>
    public static (int X, int Y, bool Empty) SpotFor(PlaceShape shape, IEnumerable<(PlaceShape Shape, int X, int Y)> others)
    {
        var taken = others.ToList();
        var best = (X: 0, Y: 0, Covered: long.MaxValue);
        for (var y = Top + shape.HalfHeight; y <= Bottom - shape.HalfHeight; y += Step)
        {
            for (var x = Left + shape.HalfWidth; x <= Right - shape.HalfWidth; x += Step)
            {
                var covered = taken.Sum(o => Covered(shape, x, y, o.Shape, o.X, o.Y));
                if (covered == 0) return (x, y, true);
                if (covered < best.Covered) best = (x, y, covered);
            }
        }

        return (best.X, best.Y, false);
    }

    // How much of b lies within a and the gap around it.
    private static long Covered(PlaceShape a, int ax, int ay, PlaceShape b, int bx, int by)
    {
        long width = Math.Min(ax + a.HalfWidth + Gap, bx + b.HalfWidth) - Math.Max(ax - a.HalfWidth - Gap, bx - b.HalfWidth);
        long height = Math.Min(ay + a.HalfHeight + Gap, by + b.HalfHeight) - Math.Max(ay - a.HalfHeight - Gap, by - b.HalfHeight);
        return width > 0 && height > 0 ? width * height : 0;
    }
}
