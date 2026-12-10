using QRCoder;

namespace NileSpice.Web.Tickets;

/// <summary>The square code on a ticket. Scanned at the door, it opens the booking for the staff.</summary>
public static class BookingQr
{
    public static string Link(string publicUrl, string code) => $"{publicUrl.TrimEnd('/')}/bookings/{code}";

    /// <summary>Black on white with a clear edge, which phone cameras read best. It grows to fill whatever holds it.</summary>
    public static string Svg(string link)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(link, QRCodeGenerator.ECCLevel.M);
        using var code = new SvgQRCode(data);
        return code.GetGraphic(8, "#000000", "#ffffff", drawQuietZones: true, sizingMode: SvgQRCode.SizingMode.ViewBoxAttribute);
    }

    /// <summary>The same code as a picture, for emails, sharp on phone screens at the size the email shows it.</summary>
    public static byte[] Png(string link)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(link, QRCodeGenerator.ECCLevel.M);
        return new PngByteQRCode(data).GetGraphic(10);
    }
}
