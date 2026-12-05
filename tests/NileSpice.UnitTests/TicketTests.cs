using System.Runtime.CompilerServices;
using System.Xml.Linq;
using NileSpice.Domain.Site;
using NileSpice.Web.Tickets;
using QuestPDF;
using QuestPDF.Fluent;

namespace NileSpice.UnitTests;

public class TicketTests
{
    private static readonly string Texts = Path.GetFullPath(Path.Combine(Folder(), "..", "..", "src", "NileSpice.Web", "Localization"));

    [Fact]
    public void Every_font_a_ticket_can_use_has_every_letter_the_site_writes()
    {
        PdfSetup.Configure();
        var arabic = new[] { "UiText.ar.resx", "CountText.ar.resx", "CountText.resx" }.SelectMany(Entries).SelectMany(e => new[] { e.Key, e.Value })
            .Append("0123456789 ٠١٢٣٤٥٦٧٨٩ + - : , ، ABCDEFGHJKLMNPQRSTUVWXYZ").ToList();
        // The Arabic file keeps the English texts as its keys. A few keys are Arabic words, which always take the Arabic pages' letters.
        var english = Entries("UiText.ar.resx").Select(e => e.Key).Where(key => !key.Any(c => c is >= '؀' and <= 'ۿ'))
            .Concat(Entries("CountText.resx").SelectMany(e => new[] { e.Key, e.Value }))
            .Append("0123456789 + - : , ABCDEFGHJKLMNPQRSTUVWXYZ").ToList();

        Settings.ThrowOnMissingTextGlyphs = true;
        try
        {
            foreach (var font in LookPart.EnglishTitleFonts.Union(LookPart.EnglishTextFonts))
            {
                // Fonts with English letters only are never asked for Arabic: those letters come from the Arabic pages' choice.
                var words = LookPart.TitleFonts.Contains(font) || LookPart.TextFonts.Contains(font) ? arabic : english;
                var pdf = Document.Create(document => document.Page(page => page.Content().Column(column =>
                {
                    foreach (var text in words)
                    {
                        column.Item().Text(text).FontFamily(font);
                        column.Item().Text(text).FontFamily(font).Bold();
                    }
                }))).GeneratePdf();
                Assert.True(pdf.Length > 0, font);
            }
        }
        finally
        {
            Settings.ThrowOnMissingTextGlyphs = false;
        }
    }

    [Fact]
    public void Every_font_an_admin_can_pick_comes_with_the_site()
    {
        var site = Path.GetFullPath(Path.Combine(Texts, "..", "wwwroot"));
        var css = File.ReadAllText(Path.Combine(site, "css", "site.css"));
        var built = typeof(PdfSetup).Assembly.GetManifestResourceNames();

        Assert.All(LookPart.EnglishTitleFonts.Union(LookPart.EnglishTextFonts), font =>
        {
            var folder = font.Replace(" ", "").ToLowerInvariant();
            string[] letters = LookPart.TitleFonts.Contains(font) || LookPart.TextFonts.Contains(font) ? ["latin", "arabic"] : ["latin"];
            foreach (var part in letters)
            {
                var file = $"{folder}/{folder}-{part}.woff2";
                Assert.True(File.Exists(Path.Combine(site, "fonts", file)), file);
                Assert.Contains($"font-family: \"{font}\"; src: url(\"../fonts/{file}\")", css);
            }

            Assert.True(File.Exists(Path.Combine(site, "fonts", folder, "OFL.txt")), font);
            Assert.Contains(built, name => name.StartsWith($"NileSpice.Web.Fonts.{folder}.", StringComparison.Ordinal) && name.EndsWith(".ttf", StringComparison.Ordinal));
        });
    }

    private static IEnumerable<(string Key, string Value)> Entries(string file) =>
        XDocument.Load(Path.Combine(Texts, file)).Root!.Elements("data").Select(data => (data.Attribute("name")!.Value, data.Element("value")!.Value));

    private static string Folder([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
}
