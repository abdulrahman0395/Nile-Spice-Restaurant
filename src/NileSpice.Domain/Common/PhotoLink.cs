namespace NileSpice.Domain.Common;

public static class PhotoLink
{
    /// <summary>Accepts a web address, a path on this site, or an embedded image.</summary>
    public static bool IsValid(string? link)
    {
        if (string.IsNullOrWhiteSpace(link)) return false;
        link = link.Trim();

        if (IsEmbedded(link)) return true;
        if (link.StartsWith('/')) return IsPathHere(link);

        return Uri.TryCreate(link, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
    }

    /// <summary>
    /// Whether every visitor's browser would ask another site for the photo: any good link that isn't plainly a path on
    /// this site or an embedded image.
    /// </summary>
    public static bool IsElsewhere(string? link) => IsValid(link) && !IsEmbedded(link!.Trim()) && !IsPathHere(link.Trim());

    private static bool IsEmbedded(string link) => link.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Browsers drop tabs and line breaks inside a link and read a backslash as a slash, so "/(tab)/x.com/a.jpg" would load
    /// from x.com. A path with any of those, or one that starts with two slashes, is not a path on this site.
    /// </summary>
    private static bool IsPathHere(string link) =>
        link.StartsWith('/') && !link.StartsWith("//") && !link.Any(c => c == '\\' || char.IsWhiteSpace(c) || char.IsControl(c));
}
