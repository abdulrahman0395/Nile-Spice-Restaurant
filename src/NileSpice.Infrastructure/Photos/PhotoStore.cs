using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NileSpice.Application.Abstractions;
using NileSpice.Domain.Common;
using NileSpice.Infrastructure.Persistence;

namespace NileSpice.Infrastructure.Photos;

internal sealed partial class PhotoStore(AppDbContext db, PhotoFolder folder, ILogger<PhotoStore> logger) : IPhotoStore
{
    private const int MaxBytes = PhotoErrors.MaxMegabytes * 1024 * 1024;

    // Opening a big photo takes a lot of memory, so only a few are opened at the same time.
    private static readonly SemaphoreSlim Opening = new(2);

    public async Task<Result<string>> SaveAsync(PhotoUpload upload, CancellationToken cancellationToken)
    {
        if (upload.Length > MaxBytes) return PhotoErrors.TooBig;

        using var file = new MemoryStream((int)upload.Length);
        await upload.Content.CopyToAsync(file, cancellationToken);

        Result<byte[]> photo;
        await Opening.WaitAsync(cancellationToken);
        try
        {
            photo = PhotoConverter.ToWebP(file.ToArray());
        }
        finally
        {
            Opening.Release();
        }

        if (photo.IsFailure) return Result<string>.Failure(photo.Errors);

        // The name is made here and never taken from the file, so nobody can choose where it is saved or guess it.
        var name = $"{Guid.NewGuid():N}.webp";

        // Not cancelled half way, because that would leave half a file behind.
        await File.WriteAllBytesAsync(Path.Combine(folder.Path, name), photo.Value, CancellationToken.None);
        return $"{PhotoFolder.Address}/{name}";
    }

    public async Task DeleteIfUnusedAsync(string? link, CancellationToken cancellationToken)
    {
        if (link is null || OwnPhoto().Match(link.Trim()) is not { Success: true } own) return;

        // People can type any link, so someone else may be using the same photo.
        if (await db.Dishes.AnyAsync(d => d.Photo == link, cancellationToken)) return;
        if (await db.Users.AnyAsync(u => u.Photo == link, cancellationToken)) return;
        if (await db.SiteParts.AnyAsync(p => p.Json.Contains(link), cancellationToken)) return;

        try
        {
            File.Delete(Path.Combine(folder.Path, own.Groups["name"].Value));
        }
        catch (IOException e)
        {
            logger.LogWarning(e, "Could not delete an unused photo");
        }
    }

    [GeneratedRegex(@"^/photos/(?<name>[0-9a-f]{32}\.webp)$")]
    private static partial Regex OwnPhoto();
}
