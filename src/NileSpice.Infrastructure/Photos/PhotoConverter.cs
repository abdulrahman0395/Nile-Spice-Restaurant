using NileSpice.Application.Abstractions;
using NileSpice.Domain.Common;
using SkiaSharp;

namespace NileSpice.Infrastructure.Photos;

/// <summary>
/// Draws the photo again from scratch, in one size and format. Whatever else was in the file is gone:
/// the place it was taken, the phone it was taken with, and anything hidden in it.
/// </summary>
public static class PhotoConverter
{
    public const int MaxSide = 1200;

    // A small file can open into an enormous picture.
    public const long MaxPixels = 60_000_000;
    private const int Quality = 82;

    private static readonly SKEncodedImageFormat[] Formats = [SKEncodedImageFormat.Jpeg, SKEncodedImageFormat.Png, SKEncodedImageFormat.Webp];

    public static Result<byte[]> ToWebP(byte[] file)
    {
        using var data = SKData.CreateCopy(file);
        using var codec = SKCodec.Create(data);
        if (codec is null || !Formats.Contains(codec.EncodedFormat)) return PhotoErrors.Unreadable;
        if ((long)codec.Info.Width * codec.Info.Height > MaxPixels) return PhotoErrors.TooManyPixels;

        var scale = Math.Min(1f, (float)MaxSide / Math.Max(codec.Info.Width, codec.Info.Height));

        // JPEG can be opened straight at a smaller size, which needs far less memory.
        var opened = codec.GetScaledDimensions(scale);
        using var bitmap = new SKBitmap();
        if (!bitmap.TryAllocPixels(new SKImageInfo(opened.Width, opened.Height, SKColorType.Rgba8888, SKAlphaType.Premul, SKColorSpace.CreateSrgb()))) return PhotoErrors.TooManyPixels;
        if (codec.GetPixels(bitmap.Info, bitmap.GetPixels()) != SKCodecResult.Success) return PhotoErrors.Unreadable;

        var width = Math.Max(1, (int)Math.Round(codec.Info.Width * scale));
        var height = Math.Max(1, (int)Math.Round(codec.Info.Height * scale));
        var turned = codec.EncodedOrigin >= SKEncodedOrigin.LeftTop;

        using var surface = SKSurface.Create(new SKImageInfo(turned ? height : width, turned ? width : height, SKColorType.Rgba8888, SKAlphaType.Premul, SKColorSpace.CreateSrgb()));
        using var picture = SKImage.FromBitmap(bitmap);
        surface.Canvas.Clear(SKColors.Transparent);
        surface.Canvas.SetMatrix(Upright(codec.EncodedOrigin, width, height));
        surface.Canvas.DrawImage(picture, new SKRect(0, 0, width, height), new SKSamplingOptions(SKCubicResampler.Mitchell));

        using var drawn = surface.Snapshot();
        using var encoded = drawn.Encode(SKEncodedImageFormat.Webp, Quality);
        return encoded is null ? PhotoErrors.Unreadable : encoded.ToArray();
    }

    /// <summary>Phones save photos sideways with a note that says how to turn them. The note is dropped, so the turn happens here.</summary>
    private static SKMatrix Upright(SKEncodedOrigin origin, float w, float h) => origin switch
    {
        SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1),
        SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1),
        SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1),
        SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightTop => new SKMatrix(0, -1, h, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, h, -1, 0, w, 0, 0, 1),
        SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, w, 0, 0, 1),
        _ => SKMatrix.Identity
    };
}
