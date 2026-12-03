namespace NileSpice.Domain.Common;

/// <summary>Text in both languages. Arabic is optional and falls back to English.</summary>
public sealed record LocalizedText
{
    public LocalizedText(string english, string? arabic = null)
    {
        English = english.Trim();
        Arabic = string.IsNullOrWhiteSpace(arabic) ? null : arabic.Trim();
    }

    public string English { get; private init; }

    public string? Arabic { get; private init; }

    public string In(Language language) => language == Language.Arabic ? Arabic ?? English : English;
}
