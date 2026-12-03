using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace NileSpice.Infrastructure.Photos;

public sealed class PhotoOptions
{
    /// <summary>Where uploaded photos are kept. A path inside the site's folder, or a full path.</summary>
    public string Folder { get; set; } = "App_Data/photos";
}

/// <summary>The folder on disk, and the address its photos have on the site.</summary>
public sealed class PhotoFolder
{
    public const string Address = "/photos";

    public PhotoFolder(IOptions<PhotoOptions> options, IHostEnvironment environment)
    {
        Path = System.IO.Path.GetFullPath(System.IO.Path.Combine(environment.ContentRootPath, options.Value.Folder));
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }
}
