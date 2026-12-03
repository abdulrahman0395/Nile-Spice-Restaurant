namespace NileSpice.Infrastructure.Activities;

/// <summary>Turns a browser's long description of itself into something short, like "Chrome, Windows".</summary>
public static class DeviceName
{
    // Order matters: Edge and Opera also say "Chrome", Chrome also says "Safari", and Android also says "Linux".
    private static readonly (string Mark, string Name)[] Browsers =
    [
        ("Edg", "Edge"), ("OPR/", "Opera"), ("SamsungBrowser/", "Samsung Internet"), ("FxiOS/", "Firefox"), ("Firefox/", "Firefox"),
        ("CriOS/", "Chrome"), ("Chrome/", "Chrome"), ("Safari/", "Safari")
    ];

    private static readonly (string Mark, string Name)[] Systems =
    [
        ("iPhone", "iPhone"), ("iPad", "iPad"), ("Android", "Android"), ("Windows", "Windows"), ("Mac OS X", "Mac"), ("Linux", "Linux")
    ];

    public static string? From(string? userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent)) return null;

        string?[] parts = [Find(Browsers), Find(Systems)];
        var known = string.Join(", ", parts.Where(p => p is not null));
        return known.Length > 0 ? known : null;

        string? Find((string Mark, string Name)[] list) => list.FirstOrDefault(i => userAgent.Contains(i.Mark, StringComparison.Ordinal)).Name;
    }
}
