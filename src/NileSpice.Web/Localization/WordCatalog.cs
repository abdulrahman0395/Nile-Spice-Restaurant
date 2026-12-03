using System.Collections;
using System.Globalization;
using System.Resources;
using NileSpice.Application.Abstractions;
using NileSpice.Domain.Site;

namespace NileSpice.Web.Localization;

/// <summary>Lists every text the site came with.</summary>
public sealed class WordCatalog : IWordCatalog
{
    private static readonly CultureInfo Arabic = CultureInfo.GetCultureInfo("ar");

    private readonly Dictionary<(WordArea, string), Word> _words;

    public WordCatalog()
    {
        // On the pages, the English sentence is the name of the text.
        var optional = PartWords.All.SelectMany(p => p.Value).Where(w => w.CanBeEmpty).Select(w => w.Key).ToHashSet();
        var pages = Read(typeof(UiText), Arabic).Select(t => new Word(WordArea.Page, t.Key, t.Key, t.Value, optional.Contains(t.Key)));

        All =
        [
            .. pages.OrderBy(w => w.English, StringComparer.OrdinalIgnoreCase),
            .. Both(WordArea.Count, typeof(CountText)),
            .. Both(WordArea.Message, typeof(ErrorText))
        ];
        _words = All.ToDictionary(w => (w.Area, w.Key));
    }

    public IReadOnlyList<Word> All { get; }

    public Word? Find(WordArea area, string key) => _words.GetValueOrDefault((area, key));

    public IReadOnlyList<Word> In(SitePart part) => [.. PartWords.Of(part).Select(w => _words[(WordArea.Page, w.Key)])];

    private static IEnumerable<Word> Both(WordArea area, Type type)
    {
        var (english, arabic) = (Read(type, CultureInfo.InvariantCulture), Read(type, Arabic));
        return english.Keys.Union(arabic.Keys).Order(StringComparer.Ordinal)
            .Select(key => new Word(area, key, english.GetValueOrDefault(key), arabic.GetValueOrDefault(key)));
    }

    private static Dictionary<string, string> Read(Type type, CultureInfo culture) =>
        new ResourceManager(type).GetResourceSet(culture, createIfNotExists: true, tryParents: false)!
            .Cast<DictionaryEntry>().ToDictionary(entry => (string)entry.Key, entry => (string)entry.Value!);
}
