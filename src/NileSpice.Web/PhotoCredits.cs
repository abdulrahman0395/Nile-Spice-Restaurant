using NileSpice.Application.Abstractions;

namespace NileSpice.Web;

/// <summary>Says who took the photos. The photos the site came with may only be used with their names.</summary>
public sealed class PhotoCredits(IWebHostEnvironment environment, ISiteContent site)
{
    private readonly Lazy<string> _original = new(() =>
    {
        using var reader = new StreamReader(environment.WebRootFileProvider.GetFileInfo("img/dishes/credits.txt").CreateReadStream());
        return reader.ReadToEnd().ReplaceLineEndings("\n").Trim();
    });

    public string Original => _original.Value;

    public string Current => site.Current.Footer.Credits ?? Original;
}
