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
        string[] files = ["UiText.ar.resx", "CountText.ar.resx", "CountText.resx"];
        var words = files.SelectMany(file => XDocument.Load(Path.Combine(Texts, file)).Root!.Elements("data"))
            .SelectMany(data => new[] { data.Attribute("name")!.Value, data.Element("value")!.Value })
            .Append("0123456789 ٠١٢٣٤٥٦٧٨٩ + - : , ، ABCDEFGHJKLMNPQRSTUVWXYZ")
            .ToList();

        Settings.ThrowOnMissingTextGlyphs = true;
        try
        {
            foreach (var font in LookPart.TitleFonts.Union(LookPart.TextFonts))
            {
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

    private static string Folder([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
}
