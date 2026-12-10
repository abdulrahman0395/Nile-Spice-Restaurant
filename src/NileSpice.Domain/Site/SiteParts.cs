using NileSpice.Domain.Common;

namespace NileSpice.Domain.Site;

/// <summary>The parts of the site an admin can edit.</summary>
public enum SitePart
{
    Welcome,
    Dishes,
    Story,
    Visit,
    Hours,
    Look,
    Footer,
    Emails,
    BookedEmail,
    ReminderEmail,
    CancelledEmail,
    RestaurantCancelledEmail,
    NobodyCameEmail
}

/// <summary>The top of the home page. Without a photo, the stitched pattern shows.</summary>
public sealed record WelcomePart(string? Photo)
{
    public static readonly WelcomePart Default = new(Photo: null);
}

/// <summary>The best dishes on the home page.</summary>
public sealed record DishesPart(bool IsShown, int Count)
{
    public const int MaxCount = 12;

    public static readonly DishesPart Default = new(true, 3);
}

public sealed record StoryPart(bool IsShown, string Photo)
{
    public static readonly StoryPart Default = new(true, "/img/grill.jpg");
}

/// <summary>Where the restaurant is and how to call it.</summary>
public sealed record VisitPart(bool IsShown, IReadOnlyList<string> Phones, string? MapLink)
{
    public const int MaxPhones = 4;

    public static readonly VisitPart Default = new(
        true,
        ["(02) 37022421", "(+20) 1127536866"],
        "https://www.google.com/maps/place/42+El+Tahrir,+Ad+Dawawin,+Abdeen,+Cairo+Governorate/@30.0445321,31.2344156,17z/data=!3m1!4b1!4m9!1m2!2m1!1s42+Tahrir+St+Downtown+Cairo!3m5!1s0x145840c634eea563:0xa79a7eaabb50830d!8m2!3d30.0445275!4d31.2369905!15sChs0MiBUYWhyaXIgU3QgRG93bnRvd24gQ2Fpcm-SARBnZW9jb2RlZF9hZGRyZXNz4AEA");
}

/// <summary>Logo, letters and colors. Without a logo of its own, the site keeps the drawn one.</summary>
/// <param name="EnglishTitleFont">Letters of the titles on English pages. Without them, English pages use <paramref name="TitleFont"/>.</param>
/// <param name="EnglishTextFont">Letters of the text on English pages. Without them, English pages use <paramref name="TextFont"/>.</param>
public sealed record LookPart(
    string? Logo, string TitleFont, string TextFont, Palette Colors, string? EnglishTitleFont = null, string? EnglishTextFont = null)
{
    /// <summary>These have Arabic letters as well as English ones.</summary>
    public static readonly IReadOnlyList<string> TitleFonts = ["Rakkas", "Lalezar", "El Messiri", "Cairo"];

    public static readonly IReadOnlyList<string> TextFonts = ["Mada", "Cairo", "El Messiri"];

    /// <summary>What English pages can use: any of the above, or these, which have English letters only.</summary>
    public static readonly IReadOnlyList<string> EnglishTitleFonts = [.. TitleFonts, "Fraunces", "DM Serif Display", "Abril Fatface", "Josefin Sans"];

    public static readonly IReadOnlyList<string> EnglishTextFonts = [.. TextFonts, "Nunito Sans", "Lora", "Work Sans", "Libre Franklin"];

    public static readonly LookPart Default = new(Logo: null, TitleFonts[0], TextFonts[0], Palette.Default);

    public string TitleFontFor(Language language) => language == Language.English ? EnglishTitleFont ?? TitleFont : TitleFont;

    public string TextFontFor(Language language) => language == Language.English ? EnglishTextFont ?? TextFont : TextFont;
}

/// <summary>The bottom of every page. <see cref="Credits"/> says who took the photos; null means the list the site came with.</summary>
public sealed record FooterPart(string? DesignerLink, string? Credits)
{
    public const int MaxCreditsLength = 20_000;

    public static readonly FooterPart Default = new(DesignerLink: "https://www.facebook.com/abdoan203", Credits: null);
}
