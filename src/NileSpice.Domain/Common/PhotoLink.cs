namespace NileSpice.Domain.Common;

public static class PhotoLink
{
    /// <summary>Accepts a web address, a path on this site, or an embedded image.</summary>
    public static bool IsValid(string? link)
    {
        if (string.IsNullOrWhiteSpace(link)) return false;
        link = link.Trim();

        if (link.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase)) return true;
        if (link.StartsWith('/')) return !link.StartsWith("//") && !link.StartsWith("/\\");

        return Uri.TryCreate(link, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
    }
}
