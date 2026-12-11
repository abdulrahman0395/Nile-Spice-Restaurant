using System.Text;
using NileSpice.Domain.Common;
using NileSpice.Domain.Site;

namespace NileSpice.Web;

/// <summary>Turns the admin's colors and letters into styles. What didn't change keeps the hand-picked shades in site.css.</summary>
public static class Theme
{
    // The darker red the drawings use for the lotus's edges.
    private const string DeepSecond = "#6b0a30";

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
        var second = Rgb.Parse(colors.Second);
        return svg
            .Replace(Palette.Default.Main, "{main}").Replace(Palette.Default.Second, "{second}").Replace(DeepSecond, "{deep}")
            .Replace(Palette.Default.Accent, "{accent}")
            .Replace("{main}", colors.Main).Replace("{second}", colors.Second).Replace("{deep}", Deep(second).ToString())
            .Replace("{accent}", colors.Accent);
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

    private static void AddColors(StringBuilder css, LookPart look)
    {
        var colors = look.Colors;
        var original = Palette.Default;
        if (colors.Main != original.Main)
        {
            var main = Rgb.Parse(colors.Main);
            Add("main", main);
            Add("main-deep", Deep(main));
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
