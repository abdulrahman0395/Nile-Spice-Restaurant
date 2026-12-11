using System.Text;
using NileSpice.Domain.Common;
using NileSpice.Domain.Site;

namespace NileSpice.Web;

/// <summary>Turns the admin's colors and letters into styles. What didn't change keeps the hand-picked shades in site.css.</summary>
public static class Theme
{
    // The darker red the drawings use for the lotus's edges.
    private const string DeepSecond = "#6b0a30";

    // The hand-picked lighter shades of the first colors: light teal water, a bright lotus and its near-white petals.
    private const string MainLight = "#3fa79f";
    private const string SecondLight = "#cf1f5f";
    private const string PaleSecond = "#fff7fa";

    /// <summary>Null when nothing changed. English pages can have letters of their own.</summary>
    public static string? Css(LookPart look, Language language)
    {
        var css = new StringBuilder();
        AddColors(css, look);
        AddFonts(css, look, language);
        return css.Length > 0 ? $":root{{{css}}}" : null;
    }

    /// <summary>The file with the letters of the titles, so it loads early.</summary>
    public static string TitleFontFile(LookPart look, Language language)
    {
        var name = look.TitleFontFor(language).Replace(" ", "").ToLowerInvariant();
        return $"/fonts/{name}/{name}-{(language == Language.Arabic ? "arabic" : "latin")}.woff2";
    }

    /// <summary>Some letters come in many weights, and their light one is too thin for a title.</summary>
    public static int TitleWeight(string font) => font switch
    {
        "Cairo" or "El Messiri" or "Josefin Sans" => 700,
        "Fraunces" => 600,
        _ => 400
    };

    public static string Logo(LookPart look) => look.Logo ?? Picture(look, "/img/logo/mark.svg");

    public static string Icon(LookPart look) => Picture(look, "/favicon.svg");

    /// <summary>
    /// The drawn pictures in the admin's colors: the lotus in the second color and the water in the main one. What isn't one of
    /// the site's colors stays.
    /// </summary>
    public static string Paint(string svg, Palette colors)
    {
        var (first, main, second) = (Palette.Default, Rgb.Parse(colors.Main), Rgb.Parse(colors.Second));
        var painted = svg
            .Replace(first.Main, "{main}").Replace(first.Second, "{second}").Replace(DeepSecond, "{deep}").Replace(first.Accent, "{accent}");

        // The first colors keep their hand-picked lighter shades. Other colors get their own.
        if (colors.Main != first.Main) painted = painted.Replace(MainLight, "{main-light}");
        if (colors.Second != first.Second) painted = painted.Replace(SecondLight, "{second-light}").Replace(PaleSecond, "{pale}");

        return painted
            .Replace("{main}", colors.Main).Replace("{second}", colors.Second).Replace("{deep}", Deep(second).ToString())
            .Replace("{accent}", colors.Accent).Replace("{main-light}", Light(main).ToString())
            .Replace("{second-light}", Light(second).ToString()).Replace("{pale}", Pale(second).ToString());
    }

    /// <summary>The address changes with the colors, so nobody keeps an old picture.</summary>
    private static string Picture(LookPart look, string original)
    {
        var (colors, first) = (look.Colors, Palette.Default);
        if ((colors.Main, colors.Accent, colors.Second) == (first.Main, first.Accent, first.Second)) return original;

        var name = Path.GetFileNameWithoutExtension(original);
        return $"/theme/{name}.svg?v={colors.Main[1..]}{colors.Accent[1..]}{colors.Second[1..]}";
    }

    private static Rgb Deep(Rgb main) => main.Mix(Rgb.Black, .24);

    /// <summary>The same color, brighter and a little lighter, for drawings laid over it.</summary>
    private static Rgb Light(Rgb color)
    {
        return new Rgb(Up(color.R), Up(color.G), Up(color.B)).Mix(Rgb.White, .15);

        static byte Up(byte value) => (byte)Math.Min(255, Math.Round(value * 1.45));
    }

    /// <summary>Nearly white, with a hint of the color.</summary>
    private static Rgb Pale(Rgb color) => color.Mix(Rgb.White, .94);

    private static void AddColors(StringBuilder css, LookPart look)
    {
        var colors = look.Colors;
        var original = Palette.Default;
        if (colors.Main != original.Main)
        {
            var main = Rgb.Parse(colors.Main);
            Add("main", main);
            Add("main-deep", Deep(main));
            Add("main-light", Light(main));
        }

        if (colors.Accent != original.Accent)
        {
            var accent = Rgb.Parse(colors.Accent);
            Add("bright", accent);
            Add("bright-light", accent.Mix(Rgb.White, .25));
            Add("bright-deep", accent.Mix(Rgb.Black, .3));
            Add("star-edge", accent.Mix(Rgb.Black, .5));
        }

        if (colors.Second != original.Second)
        {
            var second = Rgb.Parse(colors.Second);
            Add("second", second);
            Add("second-deep", second.Mix(Rgb.Black, .26));
            Add("second-light", Light(second));
            Add("pale", Pale(second));
        }

        AddPicture("border", "/img/border.svg");
        AddPicture("star", "/img/star.svg");

        if (colors.Soft == original.Soft && colors.Ink == original.Ink) return;

        var (soft, ink) = (Rgb.Parse(colors.Soft), Rgb.Parse(colors.Ink));
        Add("soft", soft);
        Add("ink", ink);
        Add("line", soft.Mix(ink, .13));
        Add("edge", ink.Mix(Rgb.White, .5));
        Add("muted", colors.FindMuted());

        void Add(string name, Rgb color) => css.Append($"--{name}:{color};");

        void AddPicture(string name, string file)
        {
            var picture = Picture(look, file);
            if (picture != file) css.Append($"--{name}-picture:url(\"{picture}\");");
        }
    }

    private static void AddFonts(StringBuilder css, LookPart look, Language language)
    {
        var title = look.TitleFontFor(language);
        if (title != LookPart.Default.TitleFont && LookPart.EnglishTitleFonts.Contains(title))
        {
            css.Append($"--display:{Families(title, look.TitleFont, LookPart.TitleFonts)}Georgia,serif;--display-weight:{TitleWeight(title)};");
        }

        var text = look.TextFontFor(language);
        if (text != LookPart.Default.TextFont && LookPart.EnglishTextFonts.Contains(text))
        {
            css.Append($"--body:{Families(text, look.TextFont, LookPart.TextFonts)}\"Segoe UI\",sans-serif;");
        }
    }

    /// <summary>Arabic on an English page, such as a guest's name, takes the letters of the Arabic pages.</summary>
    private static string Families(string font, string arabic, IReadOnlyList<string> withArabic) =>
        font == arabic || !withArabic.Contains(arabic) ? $"\"{font}\"," : $"\"{font}\",\"{arabic}\",";
}
