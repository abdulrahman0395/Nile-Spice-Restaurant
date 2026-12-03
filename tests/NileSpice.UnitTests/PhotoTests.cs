using System.Text;
using NileSpice.Application.Abstractions;
using NileSpice.Infrastructure.Photos;
using SkiaSharp;

namespace NileSpice.UnitTests;

public class PhotoTests
{
    private const string Secret = "taken at home";

    [Theory]
    [InlineData(SKEncodedImageFormat.Jpeg, 2000, 1000, 1200, 600)]
    [InlineData(SKEncodedImageFormat.Png, 1000, 2000, 600, 1200)]
    [InlineData(SKEncodedImageFormat.Webp, 4000, 4000, 1200, 1200)]
    [InlineData(SKEncodedImageFormat.Jpeg, 300, 200, 300, 200)]
    [InlineData(SKEncodedImageFormat.Png, 3000, 1, 1200, 1)]
    public void Big_photos_are_shrunk_and_all_become_webp(SKEncodedImageFormat format, int width, int height, int newWidth, int newHeight)
    {
        var photo = PhotoConverter.ToWebP(Draw(format, width, height)).Value;

        using var codec = SKCodec.Create(new MemoryStream(photo));
        Assert.Equal((SKEncodedImageFormat.Webp, newWidth, newHeight), (codec.EncodedFormat, codec.Info.Width, codec.Info.Height));
    }

    // The number a phone writes in the file, then the corners people should see: top left, top right, bottom left, bottom right.
    // In the file they are red, green, blue, white.
    [Theory]
    [InlineData(1, "RGBW", false)]
    [InlineData(2, "GRWB", false)]
    [InlineData(3, "WBGR", false)]
    [InlineData(4, "BWRG", false)]
    [InlineData(5, "RBGW", true)]
    [InlineData(6, "BRWG", true)]
    [InlineData(7, "WGBR", true)]
    [InlineData(8, "GWRB", true)]
    public void Sideways_photos_are_turned_upright(byte orientation, string corners, bool turned)
    {
        var photo = PhotoConverter.ToWebP(WithNotes(Draw(SKEncodedImageFormat.Jpeg, 200, 100), orientation)).Value;

        using var bitmap = SKBitmap.Decode(photo);
        Assert.Equal(turned ? (100, 200) : (200, 100), (bitmap.Width, bitmap.Height));
        var (right, bottom) = (bitmap.Width - 10, bitmap.Height - 10);
        Assert.Equal(corners, string.Concat(new[] { (10, 10), (right, 10), (10, bottom), (right, bottom) }.Select(p => Name(bitmap.GetPixel(p.Item1, p.Item2)))));
    }

    [Fact]
    public void Hidden_notes_do_not_come_along()
    {
        var file = WithNotes([.. Draw(SKEncodedImageFormat.Jpeg, 200, 100), .. "<script>alert(1)</script>"u8], 1);
        Assert.Contains(Secret, Encoding.Latin1.GetString(file));

        var photo = Encoding.Latin1.GetString(PhotoConverter.ToWebP(file).Value);

        Assert.DoesNotContain(Secret, photo);
        Assert.DoesNotContain("script", photo);
        Assert.DoesNotContain("EXIF", photo);
    }

    [Fact]
    public void See_through_parts_stay_see_through()
    {
        using var surface = SKSurface.Create(new SKImageInfo(50, 50, SKColorType.Rgba8888, SKAlphaType.Premul));
        surface.Canvas.Clear(SKColors.Transparent);
        using var image = surface.Snapshot();

        using var bitmap = SKBitmap.Decode(PhotoConverter.ToWebP(image.Encode(SKEncodedImageFormat.Png, 100).ToArray()).Value);

        Assert.Equal(0, bitmap.GetPixel(25, 25).Alpha);
    }

    public static TheoryData<byte[]> NotPhotos => new()
    {
        Array.Empty<byte>(),
        "just some text"u8.ToArray(),
        "<!DOCTYPE html><script>alert(1)</script>"u8.ToArray(),
        "<svg xmlns='http://www.w3.org/2000/svg' width='9' height='9'><script>alert(1)</script></svg>"u8.ToArray(),
        "%PDF-1.7 not a photo"u8.ToArray(),
        Convert.FromBase64String("R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7"),
        "ÿØÿà starts like a photo"u8.ToArray(),
        Draw(SKEncodedImageFormat.Jpeg, 400, 400)[..300],
        Draw(SKEncodedImageFormat.Png, 400, 400)[..^200]
    };

    [Theory]
    [MemberData(nameof(NotPhotos), DisableDiscoveryEnumeration = true)]
    public void Anything_else_is_refused(byte[] file) => Assert.Equal([PhotoErrors.Unreadable], PhotoConverter.ToWebP(file).Errors);

    [Fact]
    public void A_small_file_cannot_open_into_an_enormous_photo()
    {
        using var surface = SKSurface.Create(new SKImageInfo(10_000, 6_001, SKColorType.Gray8));
        using var image = surface.Snapshot();
        var file = image.Encode(SKEncodedImageFormat.Png, 100).ToArray();

        Assert.True(file.Length < 1_000_000);
        Assert.Equal([PhotoErrors.TooManyPixels], PhotoConverter.ToWebP(file).Errors);
    }

    private static byte[] Draw(SKEncodedImageFormat format, int width, int height)
    {
        using var surface = SKSurface.Create(new SKImageInfo(width, height));
        using var paint = new SKPaint();
        var (x, y) = (width / 2f, height / 2f);
        foreach (var (color, left, top) in new[] { (SKColors.Red, 0f, 0f), (SKColors.Lime, x, 0f), (SKColors.Blue, 0f, y), (SKColors.White, x, y) })
        {
            paint.Color = color;
            surface.Canvas.DrawRect(left, top, width, height, paint);
        }

        using var image = surface.Snapshot();
        return image.Encode(format, 95).ToArray();
    }

    /// <summary>Adds what a phone adds to a JPEG: how to turn it, and a description.</summary>
    private static byte[] WithNotes(byte[] jpeg, byte orientation)
    {
        var text = Encoding.ASCII.GetBytes(Secret + '\0');
        byte[] notes =
        [
            .. "Exif\0\0"u8, .. "MM\0*"u8, 0, 0, 0, 8,
            0, 2,
            0x01, 0x0E, 0, 2, 0, 0, 0, (byte)text.Length, 0, 0, 0, 38,
            0x01, 0x12, 0, 3, 0, 0, 0, 1, 0, orientation, 0, 0,
            0, 0, 0, 0,
            .. text
        ];
        return [.. jpeg[..2], 0xFF, 0xE1, 0, (byte)(notes.Length + 2), .. notes, .. jpeg[2..]];
    }

    private static char Name(SKColor c) => (c.Red > 128, c.Green > 128, c.Blue > 128) switch
    {
        (true, false, false) => 'R',
        (false, true, false) => 'G',
        (false, false, true) => 'B',
        (true, true, true) => 'W',
        _ => '?'
    };
}
