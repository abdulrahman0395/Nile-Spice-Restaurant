using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using NileSpice.Web.Localization;

namespace NileSpice.UnitTests;

public partial class LanguageTests
{
    private static readonly string Root = FindRoot();
    private readonly IStringLocalizerFactory _localizers = new ServiceCollection().AddLogging().AddLocalization()
        .BuildServiceProvider().GetRequiredService<IStringLocalizerFactory>();

    [Fact]
    public void Every_page_text_has_Arabic()
    {
        var web = Path.Combine(Root, "src", "NileSpice.Web");
        var files = Directory.EnumerateFiles(web, "*.*", SearchOption.AllDirectories)
            .Where(f => (f.EndsWith(".cs") || f.EndsWith(".cshtml")) && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"));
        var used = files.SelectMany(f => KeyInCode().Matches(File.ReadAllText(f))).Select(m => m.Groups["key"].Value).ToHashSet();

        var arabic = In("ar", () => _localizers.Create(typeof(UiText)).GetAllStrings(includeParentCultures: true).Select(s => s.Name).ToHashSet());

        Assert.True(used.Count > 100);
        Assert.Empty(used.Except(arabic));
        Assert.Empty(arabic.Except(used).Except(["Google", "{0} added to the menu.", "{0} saved."]));
    }

    [Fact]
    public void Every_error_code_has_both_languages()
    {
        string[] folders = [Path.Combine(Root, "src", "NileSpice.Domain"), Path.Combine(Root, "src", "NileSpice.Application")];
        var codes = folders.SelectMany(f => Directory.EnumerateFiles(f, "*.cs", SearchOption.AllDirectories))
            .SelectMany(f => ErrorCode().Matches(File.ReadAllText(f))).Select(m => m.Groups["code"].Value).ToHashSet();

        Assert.True(codes.Count >= 25);
        foreach (var language in new[] { "en", "ar" })
        {
            var known = In(language, () => _localizers.Create(typeof(ErrorText)).GetAllStrings(includeParentCultures: language == "en").Select(s => s.Name).ToHashSet());
            Assert.Empty(codes.Except(known));
        }
    }

    [Theory]
    [InlineData(0, "مفيش أطباق")]
    [InlineData(1, "طبق واحد")]
    [InlineData(2, "طبقين")]
    [InlineData(3, "٣ أطباق")]
    [InlineData(10, "١٠ أطباق")]
    [InlineData(11, "١١ طبق")]
    [InlineData(99, "٩٩ طبق")]
    [InlineData(100, "١٠٠ طبق")]
    [InlineData(102, "١٠٢ طبق")]
    [InlineData(103, "١٠٣ أطباق")]
    public void Arabic_counts_use_the_right_plural(int count, string expected) =>
        Assert.Equal(expected, In("ar", () => Arabic().Count("dish", count)));

    [Theory]
    [InlineData(0, "0 dishes")]
    [InlineData(1, "1 dish")]
    [InlineData(2, "2 dishes")]
    public void English_counts_use_the_right_plural(int count, string expected) =>
        Assert.Equal(expected, In("en", () => English().Count("dish", count)));

    [Theory]
    [InlineData(60, "1 hour", "ساعة")]
    [InlineData(90, "1½ hours", "ساعة ونص")]
    [InlineData(120, "2 hours", "ساعتين")]
    [InlineData(150, "2½ hours", "ساعتين ونص")]
    [InlineData(180, "3 hours", "٣ ساعات")]
    [InlineData(630, "10½ hours", "١٠ ساعات ونص")]
    [InlineData(660, "11 hours", "١١ ساعة")]
    [InlineData(810, "13½ hours", "١٣ ساعة ونص")]
    public void Stays_are_said_in_hours_and_halves(int minutes, string english, string arabic) =>
        Assert.Equal((english, arabic), (In("en", () => English().Length(minutes)), In("ar", () => Arabic().Length(minutes))));

    [Fact]
    public void Each_language_writes_numbers_its_own_way()
    {
        var (en, ar) = (English(), Arabic());

        Assert.Equal(("85 LE", "٨٥ ج.م"), (In("en", () => en.Price(85)), In("ar", () => ar.Price(85))));
        Assert.Equal(("4.8", "٤٫٨"), (en.Rating(4.8), ar.Rating(4.8)));
        Assert.Equal(("14 March 1990", "١٤ مارس ١٩٩٠"), (en.Date(new DateOnly(1990, 3, 14)), ar.Date(new DateOnly(1990, 3, 14))));
        Assert.Equal(("2:00 AM", "٢:٠٠ ص"), (en.Time(26 * 60), ar.Time(26 * 60)));
        Assert.Equal(("Wednesday", "الأربع"), (en.Day(DayOfWeek.Wednesday), ar.Day(DayOfWeek.Wednesday)));
        Assert.Equal(("Dec", "ديسمبر"), (en.Month(new DateOnly(2026, 12, 2)), ar.Month(new DateOnly(2026, 12, 2))));
        Assert.Equal(("ltr", "rtl"), (en.Direction, ar.Direction));
    }

    [Theory]
    [InlineData("2026-12-02T17:24:50Z", "2 December 2026, 7:24 PM", "٢ ديسمبر ٢٠٢٦، ٧:٢٤ م")]
    [InlineData("2026-12-31T23:30:00Z", "1 January 2027, 1:30 AM", "١ يناير ٢٠٢٧، ١:٣٠ ص")]
    [InlineData("2026-07-01T21:30:00Z", "2 July 2026, 12:30 AM", "٢ يوليو ٢٠٢٦، ١٢:٣٠ ص")]
    public void Moments_are_shown_in_Cairo_time(string utc, string english, string arabic) =>
        Assert.Equal((english, arabic), (English().Moment(DateTimeOffset.Parse(utc)), Arabic().Moment(DateTimeOffset.Parse(utc))));

    // Words people write in formal Arabic but don't say in Egypt.
    [Fact]
    public void The_Arabic_is_the_way_people_talk_in_Egypt()
    {
        string[] formal = ["كلمة المرور", "البريد الإلكتروني", "بريدك", "الآن", "غدًا", "هذا", "هذه", "الذي", "التي", "ليس", "سوف", "لن ", "لم ", "إذا ", "يمكنك", "قائمتنا"];
        var texts = new[] { typeof(UiText), typeof(ErrorText), typeof(CountText) }
            .SelectMany(type => In("ar", () => _localizers.Create(type).GetAllStrings(includeParentCultures: false).Select(s => s.Value).ToList()))
            .ToList();

        Assert.True(texts.Count > 250);
        Assert.Empty(texts.SelectMany(text => formal.Where(word => $" {text} ".Contains($" {word.Trim()} ") || (word.Length > 5 && text.Contains(word)))));
    }

    private EnglishTextFormat English() => new(new StringLocalizer<CountText>(_localizers), new StringLocalizer<UiText>(_localizers));

    private ArabicTextFormat Arabic() => new(new StringLocalizer<CountText>(_localizers), new StringLocalizer<UiText>(_localizers));

    private static T In<T>(string language, Func<T> action)
    {
        var before = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = new CultureInfo(language);
        try
        {
            return action();
        }
        finally
        {
            CultureInfo.CurrentUICulture = before;
        }
    }

    private static string FindRoot([CallerFilePath] string path = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, "..", ".."));

    // L["..."], Text["..."], text["..."] and ErrorMessage = "..."
    [GeneratedRegex("""(?:\b(?:L|Text|text)\[|ErrorMessage = )"(?<key>[^"]+)"(?=[\],) ])""")]
    private static partial Regex KeyInCode();

    [GeneratedRegex("""(?:new\(|NotFound\(|Conflict\(|Forbidden\(|WithErrorCode\()"(?<code>[a-z][a-z.\-]+)""")]
    private static partial Regex ErrorCode();
}
