using System.Globalization;
using Microsoft.Extensions.Localization;
using NileSpice.Domain.Common;
using NileSpice.Domain.Restaurant;

namespace NileSpice.Web.Localization;

/// <summary>Strategy pattern: each language has its own way to write numbers, prices, dates and counts.</summary>
public interface ITextFormat
{
    Language Language { get; }

    string Code { get; }

    string Direction { get; }

    string Number(int value);

    string Price(int pounds);

    string Rating(double value);

    string Date(DateOnly date);

    /// <summary>Minutes from midnight, for example 600 for 10:00 AM.</summary>
    string Time(int minutes);

    /// <summary>Date and time on the restaurant's clock.</summary>
    string Moment(DateTimeOffset moment);

    string Day(DayOfWeek day);

    /// <summary>Short month name, for charts.</summary>
    string Month(DateOnly date);

    string Count(string noun, int count);

    /// <summary>Every plural form of a noun, for the script on the menu page.</summary>
    IReadOnlyDictionary<string, string> CountForms(string noun);
}

/// <summary>Factory: picks the strategy for the visitor's language.</summary>
public static class TextFormatFactory
{
    public static ITextFormat Create(IServiceProvider services)
    {
        return For(Languages.Current, services.GetRequiredService<IStringLocalizer<CountText>>(), services.GetRequiredService<IStringLocalizer<UiText>>());
    }

    /// <summary>For a reader who isn't the visitor, such as the guest an email goes to.</summary>
    public static ITextFormat For(Language language, IStringLocalizer<CountText> counts, IStringLocalizer<UiText> text) =>
        language == Language.Arabic ? new ArabicTextFormat(counts, text) : new EnglishTextFormat(counts, text);
}

public abstract class TextFormat(IStringLocalizer<CountText> counts, IStringLocalizer<UiText> text, CultureInfo culture, string[] pluralForms) : ITextFormat
{
    public abstract Language Language { get; }

    public abstract string Code { get; }

    public abstract string Direction { get; }

    public string Number(int value) => Digits(value.ToString(CultureInfo.InvariantCulture));

    public string Price(int pounds) => text["{0} LE", Number(pounds)];

    public string Rating(double value) => Digits(value.ToString("0.0", CultureInfo.InvariantCulture));

    public string Date(DateOnly date) => Digits(date.ToString("d MMMM yyyy", culture));

    public string Time(int minutes) => Digits(new TimeOnly(minutes / 60 % 24, minutes % 60).ToString("h:mm tt", culture));

    public string Moment(DateTimeOffset moment)
    {
        var cairo = CairoTime.From(moment).DateTime;
        return $"{Date(DateOnly.FromDateTime(cairo))}{Comma} {Time((int)cairo.TimeOfDay.TotalMinutes)}";
    }

    public virtual string Day(DayOfWeek day) => culture.DateTimeFormat.GetDayName(day);

    public string Month(DateOnly date) => culture.DateTimeFormat.GetAbbreviatedMonthName(date.Month);

    public string Count(string noun, int count) => counts[$"{noun}.{PluralForm(count)}", Number(count)];

    public IReadOnlyDictionary<string, string> CountForms(string noun) =>
        pluralForms.ToDictionary(form => form, form => counts[$"{noun}.{form}"].Value);

    protected abstract string Comma { get; }

    protected abstract string PluralForm(int count);

    protected virtual string Digits(string number) => number;
}

public sealed class EnglishTextFormat(IStringLocalizer<CountText> counts, IStringLocalizer<UiText> text)
    : TextFormat(counts, text, CultureInfo.GetCultureInfo("en-US"), ["one", "other"])
{
    public override Language Language => Language.English;

    public override string Code => "en";

    public override string Direction => "ltr";

    protected override string Comma => ",";

    protected override string PluralForm(int count) => count == 1 ? "one" : "other";
}

public sealed class ArabicTextFormat(IStringLocalizer<CountText> counts, IStringLocalizer<UiText> text)
    : TextFormat(counts, text, CultureInfo.GetCultureInfo("ar-EG"), ["zero", "one", "two", "few", "many", "other"])
{
    public override Language Language => Language.Arabic;

    public override string Code => "ar";

    public override string Direction => "rtl";

    protected override string Comma => "،";

    // The way people in Egypt say them.
    public override string Day(DayOfWeek day) => day switch
    {
        DayOfWeek.Sunday => "الحد",
        DayOfWeek.Monday => "الاتنين",
        DayOfWeek.Tuesday => "التلات",
        DayOfWeek.Wednesday => "الأربع",
        DayOfWeek.Thursday => "الخميس",
        DayOfWeek.Friday => "الجمعة",
        _ => "السبت"
    };

    protected override string PluralForm(int count) => (count, count % 100) switch
    {
        (0, _) => "zero",
        (1, _) => "one",
        (2, _) => "two",
        (_, >= 3 and <= 10) => "few",
        (_, >= 11) => "many",
        _ => "other"
    };

    protected override string Digits(string number) => string.Create(number.Length, number, static (span, source) =>
    {
        for (var i = 0; i < span.Length; i++)
        {
            span[i] = source[i] switch
            {
                >= '0' and <= '9' => (char)('٠' + (source[i] - '0')),
                '.' => '٫',
                _ => source[i]
            };
        }
    });
}
