namespace NileSpice.Web;

public sealed class SiteOptions
{
    /// <summary>The site's own address. Used for links in emails.</summary>
    public string PublicUrl { get; set; } = "";

    public bool IsValid =>
        Uri.TryCreate(PublicUrl, UriKind.Absolute, out var url) && (url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps);
}
