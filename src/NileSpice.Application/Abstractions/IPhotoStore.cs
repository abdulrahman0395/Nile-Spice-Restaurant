using NileSpice.Domain.Common;

namespace NileSpice.Application.Abstractions;

/// <summary>A file someone chose on their device. It may be anything until the store has checked it.</summary>
public sealed record PhotoUpload(Stream Content, long Length);

public interface IPhotoStore
{
    /// <summary>Checks that the file really is a photo, shrinks it, keeps it, and returns its link.</summary>
    Task<Result<string>> SaveAsync(PhotoUpload upload, CancellationToken cancellationToken);

    /// <summary>Deletes a photo this site keeps, unless a dish, a person or the site itself still uses it. Other links are ignored.</summary>
    Task DeleteIfUnusedAsync(string? link, CancellationToken cancellationToken);
}

public static class PhotoErrors
{
    public const int MaxMegabytes = 10;

    public static readonly Error TooBig = new("photo.too-big", "PhotoFile");
    public static readonly Error TooManyPixels = new("photo.too-many-pixels", "PhotoFile");
    public static readonly Error Unreadable = new("photo.unreadable", "PhotoFile");
}
