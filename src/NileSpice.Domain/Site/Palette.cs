using NileSpice.Domain.Common;

namespace NileSpice.Domain.Site;

/// <summary>The site's colors. Lighter and darker shades are worked out from these.</summary>
public sealed record Palette(string Main, string Accent, string Second, string Soft, string Ink)
{
    /// <summary>Normal text.</summary>
    public const double Readable = 4.5;

    /// <summary>Large letters and lines.</summary>
    public const double Visible = 3;

    private const double Strong = 7;

    // A background that people would take for a button instead.
    private const double TooMuchForBackground = 1.6;

    public static readonly Palette Default = new("#0b6170", "#f5b324", "#8c1040", "#f0f5f4", "#0b2427");

    /// <summary>Colors that would make something on the site hard to read.</summary>
    public IReadOnlyList<Error> FindProblems()
    {
        List<Error> errors = [];
        foreach (var (field, text) in new[] { (nameof(Main), Main), (nameof(Accent), Accent), (nameof(Second), Second), (nameof(Soft), Soft), (nameof(Ink), Ink) })
        {
            if (!Rgb.TryParse(text, out _)) errors.Add(LookErrors.NotAColor with { Field = field });
        }

        if (errors.Count > 0) return errors;

        var (main, accent, second, soft, ink) = (Rgb.Parse(Main), Rgb.Parse(Accent), Rgb.Parse(Second), Rgb.Parse(Soft), Rgb.Parse(Ink));
        if (Rgb.White.Contrast(soft) > TooMuchForBackground) errors.Add(LookErrors.TooDark with { Field = nameof(Soft) });
        if (Lowest(main, Rgb.White, soft) < Readable) errors.Add(LookErrors.TooLight with { Field = nameof(Main) });
        if (Lowest(second, Rgb.White, soft) < Readable) errors.Add(LookErrors.TooLight with { Field = nameof(Second) });
        if (Lowest(ink, Rgb.White, soft) < Strong) errors.Add(LookErrors.TooLight with { Field = nameof(Ink) });

        // Only when the colors around it are fine, so one bad color isn't blamed on its neighbor too.
        if (IsFine(nameof(Ink)) && ink.Contrast(accent) < Readable) errors.Add(LookErrors.TooDark with { Field = nameof(Accent) });
        else if (IsFine(nameof(Main)) && accent.Contrast(main) < Visible) errors.Add(LookErrors.TooClose with { Field = nameof(Accent) });
        return errors;

        bool IsFine(string field) => !errors.Exists(e => e.Field == field);
    }

    /// <summary>Quieter text: as light as it can be while it still reads well.</summary>
    public Rgb FindMuted()
    {
        var (ink, soft) = (Rgb.Parse(Ink), Rgb.Parse(Soft));
        for (var share = 0.30; share > 0.01; share -= 0.05)
        {
            var muted = ink.Mix(Rgb.White, share);
            if (muted.Contrast(soft) >= Readable) return muted;
        }

        return ink;
    }

    private static double Lowest(Rgb color, Rgb first, Rgb second) => Math.Min(color.Contrast(first), color.Contrast(second));
}

public static class LookErrors
{
    public static readonly Error NotAColor = new("color.invalid");
    public static readonly Error TooLight = new("color.too-light");
    public static readonly Error TooDark = new("color.too-dark");
    public static readonly Error TooClose = new("color.too-close");
    public static readonly Error UnknownFont = new("font.unknown");
}
