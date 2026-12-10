using NileSpice.Application.Abstractions;
using NileSpice.Infrastructure.Photos;

namespace NileSpice.Web.Tickets;

/// <summary>The restaurant's mark on tickets and emails: the admin's own photo, or the drawn lotus in the site's colors.</summary>
public sealed class SiteLogo(ISiteContent site, PhotoFolder photos, IWebHostEnvironment environment)
{
    public (byte[]? Photo, string? Drawing) Find()
    {
        var look = site.Current.Look;
        if (look.Logo is { } link && Path.Combine(photos.Path, Path.GetFileName(link)) is var file && File.Exists(file))
        {
            return (File.ReadAllBytes(file), null);
        }

        using var reader = new StreamReader(environment.WebRootFileProvider.GetFileInfo("img/logo/mark.svg").CreateReadStream());
        return (null, Theme.Paint(reader.ReadToEnd(), look.Colors));
    }
}
