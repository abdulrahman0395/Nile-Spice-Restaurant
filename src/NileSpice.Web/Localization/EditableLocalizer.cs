using System.Globalization;
using Microsoft.Extensions.Localization;
using NileSpice.Application.Abstractions;
using NileSpice.Domain.Common;

namespace NileSpice.Web.Localization;

/// <summary>Decorator pattern: the texts the site came with, with the ones an admin changed on top.</summary>
public sealed class EditableLocalizerFactory(ResourceManagerStringLocalizerFactory originals, ISiteContent site) : IStringLocalizerFactory
{
    public IStringLocalizer Create(Type resourceSource) =>
        AreaOf(resourceSource) is { } area ? new EditableLocalizer(originals.Create(resourceSource), area, site) : originals.Create(resourceSource);

    public IStringLocalizer Create(string baseName, string location) => originals.Create(baseName, location);

    private static WordArea? AreaOf(Type type)
    {
        if (type == typeof(UiText)) return WordArea.Page;
        if (type == typeof(ErrorText)) return WordArea.Message;
        return type == typeof(CountText) ? WordArea.Count : null;
    }
}

public sealed class EditableLocalizer(IStringLocalizer original, WordArea area, ISiteContent site) : IStringLocalizer
{
    public LocalizedString this[string name] => Find(name) is { } text ? new LocalizedString(name, text) : original[name];

    public LocalizedString this[string name, params object[] arguments] =>
        Find(name) is { } text ? new LocalizedString(name, string.Format(CultureInfo.CurrentCulture, text, arguments)) : original[name, arguments];

    public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => original.GetAllStrings(includeParentCultures);

    private string? Find(string name) => site.Current.Words.GetValueOrDefault(new WordKey(area, name, Languages.Current));
}

public static class Languages
{
    public static Language Current => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ar" ? Language.Arabic : Language.English;
}
