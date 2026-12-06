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

        return IsElsewhere(link);
    }

    /// <summary>Whether the photo is on another site, so every visitor's browser asks that site for it.</summary>
    public static bool IsElsewhere(string? link) =>
        Uri.TryCreate(link?.Trim(), UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
