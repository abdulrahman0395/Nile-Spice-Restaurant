using QuestPDF;
using QuestPDF.Drawing;
using QuestPDF.Infrastructure;

namespace NileSpice.Web.Tickets;

public static class PdfSetup
{
    private static readonly Lazy<int> Fonts = new(RegisterFonts);

    /// <summary>
    /// The site brings its own letters, so a ticket looks the same on any server. QuestPDF is free for businesses
    /// under 1 million US dollars a year; above that, the restaurant needs a paid licence.
    /// </summary>
    public static void Configure()
    {
        Settings.License = LicenseType.Community;
        Settings.UseSystemFonts = false;

        // A name or note in letters none of the fonts have, such as an emoji, leaves a gap instead of failing the ticket.
        Settings.ThrowOnMissingTextGlyphs = false;
        _ = Fonts.Value;
    }

    private static int RegisterFonts()
    {
        var assembly = typeof(PdfSetup).Assembly;
        var files = assembly.GetManifestResourceNames().Where(name => name.EndsWith(".ttf", StringComparison.Ordinal)).ToList();
        foreach (var file in files) FontManager.RegisterFontFromEmbeddedResource(assembly, file);
        return files.Count;
    }
}
