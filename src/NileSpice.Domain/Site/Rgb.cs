using System.Globalization;

namespace NileSpice.Domain.Site;

/// <summary>A color such as #8c1040.</summary>
public readonly record struct Rgb(byte R, byte G, byte B)
{
    public static readonly Rgb White = new(255, 255, 255);
    public static readonly Rgb Black = new(0, 0, 0);

    public static bool TryParse(string? text, out Rgb color)
    {
        color = default;
        if (text is not { Length: 7 } || text[0] != '#') return false;
        if (!uint.TryParse(text.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value)) return false;

        color = new Rgb((byte)(value >> 16), (byte)(value >> 8), (byte)value);
        return true;
    }

    public static Rgb Parse(string text) => TryParse(text, out var color) ? color : throw new FormatException($"'{text}' isn't a color.");

    /// <summary>Moves this far towards the other color: 0 stays, 1 arrives.</summary>
    public Rgb Mix(Rgb other, double share)
    {
        return new Rgb(Between(R, other.R), Between(G, other.G), Between(B, other.B));

        byte Between(byte from, byte to) => (byte)Math.Round(from + (to - from) * share);
    }

    /// <summary>How well one shows on the other, from 1 (not at all) to 21. Normal text needs 4.5 (WCAG 2.2).</summary>
    public double Contrast(Rgb other)
    {
        var (light, dark) = (Math.Max(Luminance, other.Luminance), Math.Min(Luminance, other.Luminance));
        return (light + 0.05) / (dark + 0.05);
    }

    public override string ToString() => $"#{R:x2}{G:x2}{B:x2}";

    private double Luminance => 0.2126 * Linear(R) + 0.7152 * Linear(G) + 0.0722 * Linear(B);

    private static double Linear(byte channel)
    {
        var c = channel / 255.0;
        return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }
}
