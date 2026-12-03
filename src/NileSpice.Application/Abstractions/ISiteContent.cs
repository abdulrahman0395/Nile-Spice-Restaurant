using NileSpice.Domain.Common;
using NileSpice.Domain.Restaurant;
using NileSpice.Domain.Site;

namespace NileSpice.Application.Abstractions;

/// <summary>Where a text is used: on the pages, in messages about a problem, or for counted things such as "3 dishes".</summary>
public enum WordArea
{
    Page,
    Message,
    Count
}

/// <summary>Names one text in one language.</summary>
public readonly record struct WordKey(WordArea Area, string Key, Language Language);

/// <summary>Everything admins can change about the site. It starts as the design the site came with.</summary>
public sealed record SiteContent
{
    public static readonly SiteContent Default = new();

    public WelcomePart Welcome { get; init; } = WelcomePart.Default;

    public DishesPart Dishes { get; init; } = DishesPart.Default;

    public StoryPart Story { get; init; } = StoryPart.Default;

    public VisitPart Visit { get; init; } = VisitPart.Default;

    public OpeningWeek Hours { get; init; } = OpeningWeek.Default;

    public LookPart Look { get; init; } = LookPart.Default;

    public FooterPart Footer { get; init; } = FooterPart.Default;

    /// <summary>Only the texts an admin changed.</summary>
    public IReadOnlyDictionary<WordKey, string> Words { get; init; } = new Dictionary<WordKey, string>();
}

public interface ISiteContent
{
    /// <summary>Kept in memory, because every page needs it.</summary>
    SiteContent Current { get; }

    /// <summary>Saves the change, then shows it to everyone. Two admins saving at once wait for each other.</summary>
    Task ChangeAsync(Func<SiteContent, SiteContent> change, CancellationToken cancellationToken);
}

/// <summary>A text the site came with. A language that doesn't need it is null: English has fewer plural forms than Arabic.</summary>
public sealed record Word(WordArea Area, string Key, string? English, string? Arabic, bool CanBeEmpty = false);

public interface IWordCatalog
{
    IReadOnlyList<Word> All { get; }

    Word? Find(WordArea area, string key);

    /// <summary>The texts edited together with this part of the site.</summary>
    IReadOnlyList<Word> In(SitePart part);
}
