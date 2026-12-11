using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using NileSpice.Application;
using NileSpice.Application.Abstractions;
using NileSpice.Application.Abstractions.Identity;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Application.Site;
using NileSpice.Domain.Common;
using NileSpice.Domain.Restaurant;
using NileSpice.Domain.Site;
using NileSpice.Domain.Users;
using NileSpice.Web;
using NileSpice.Web.Localization;

namespace NileSpice.UnitTests;

/// <summary>What an admin may change about the site, and what keeps them from breaking it.</summary>
public class SiteTests
{
    private readonly FakeSite _site = new();
    private readonly WordCatalog _catalog = new();

    private ISender Admin()
    {
        var services = new ServiceCollection().AddLogging().AddApplication();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<ICurrentUser>(new FakeUser(Ids.Of(1), Roles.Owner));
        services.AddSingleton<ISignInService>(new FakeSignIn());
        services.AddSingleton<IActivityLog>(new FakeLog());
        services.AddSingleton<IPhotoStore>(new FakePhotos());
        services.AddSingleton<ISiteContent>(_site);
        services.AddSingleton<IWordCatalog>(_catalog);
        return services.BuildServiceProvider().GetRequiredService<ISender>();
    }

    // ---- Opening hours

    [Fact]
    public void The_week_starts_with_hours_for_every_day()
    {
        Assert.Equal(OpeningWeek.Order, OpeningWeek.Default.Days.Select(d => d.Day));
        Assert.Equal(Enum.GetValues<DayOfWeek>(), OpeningWeek.Order.Order());
        Assert.All(OpeningWeek.Default.Days, d => Assert.True(d.IsOpen && d.OpensAt < d.ClosesAt));
    }

    [Theory]
    [InlineData("10:00", "23:00", 600, 1380)]
    [InlineData("11:00", "02:00", 660, 1560)]
    [InlineData("11:00", "00:00", 660, 1440)]
    [InlineData("10:00", "10:00", 600, 2040)]
    [InlineData("00:00", "00:00", 0, 1440)]
    [InlineData("00:00", "23:59", 0, 1439)]
    public void A_closing_time_that_is_not_later_means_the_next_morning(string from, string to, int opens, int closes)
    {
        var week = OpeningWeek.Plan(Week(
            new DayPlan(DayOfWeek.Wednesday, true, TimeOnly.Parse(from), TimeOnly.Parse(to)), new DayPlan(DayOfWeek.Thursday, false, null, null))).Value;

        Assert.Equal(new OpeningHours(DayOfWeek.Wednesday, true, opens, closes), week.Days[2]);
    }

    [Fact]
    public void A_closed_day_needs_no_times_and_keeps_the_ones_it_had()
    {
        var week = OpeningWeek.Plan(Week(
            new DayPlan(DayOfWeek.Monday, false, null, null),
            new DayPlan(DayOfWeek.Tuesday, false, new TimeOnly(9, 30), new TimeOnly(1, 0)))).Value;

        Assert.Equal((false, 570, 1500), (week.Days[1].IsOpen, week.Days[1].OpensAt, week.Days[1].ClosesAt));
        Assert.False(week.Days[0].IsOpen);
    }

    [Fact]
    public void An_open_day_needs_both_times()
    {
        var result = OpeningWeek.Plan(Week(
            new DayPlan(DayOfWeek.Monday, true, null, null), new DayPlan(DayOfWeek.Sunday, true, new TimeOnly(9, 0), null)));

        Assert.Equal(
            ["hours.time.required Days[0].From", "hours.time.required Days[0].To", "hours.time.required Days[6].To"],
            result.Errors.Select(e => $"{e.Code} {e.Field}"));
    }

    [Theory]
    [InlineData(DayOfWeek.Monday, "08:00", "23:59", true, "")]
    [InlineData(DayOfWeek.Monday, "12:00", "09:00", true, "")]
    [InlineData(DayOfWeek.Monday, "12:00", "09:01", true, "hours.overlap Days[0].To")]
    [InlineData(DayOfWeek.Monday, "12:00", "09:01", false, "")]
    [InlineData(DayOfWeek.Sunday, "12:00", "09:01", true, "hours.overlap Days[6].To")]
    public void Two_days_cannot_overlap(DayOfWeek day, string from, string to, bool nextIsOpen, string expected)
    {
        // Everything else opens from 9 to 5.
        var plans = Week(new DayPlan(day, true, TimeOnly.Parse(from), TimeOnly.Parse(to)));
        var next = (Array.IndexOf([.. OpeningWeek.Order], day) + 1) % 7;
        plans[next] = plans[next] with { IsOpen = nextIsOpen };

        Assert.Equal(expected, string.Join(" ", OpeningWeek.Plan(plans).Errors.Select(e => $"{e.Code} {e.Field}")));
    }

    [Fact]
    public void The_week_needs_its_seven_days_in_order()
    {
        Assert.Equal("hours.days", OpeningWeek.Plan([]).Errors.Single().Code);
        Assert.Equal("hours.days", OpeningWeek.Plan([.. Week().Reverse()]).Errors.Single().Code);
        Assert.Equal("hours.days", OpeningWeek.Plan([.. Week().Take(6)]).Errors.Single().Code);
        Assert.True(OpeningWeek.Plan(Week()).IsSuccess);
    }

    private static DayPlan[] Week(params DayPlan[] changes) =>
        [.. OpeningWeek.Order.Select(day => changes.FirstOrDefault(c => c.Day == day) ?? new DayPlan(day, true, new TimeOnly(9, 0), new TimeOnly(17, 0)))];

    // ---- Phone numbers

    [Theory]
    [InlineData("(02) 37022421", "+20237022421")]
    [InlineData("(+20) 1127536866", "+201127536866")]
    [InlineData("01012345678", "+201012345678")]
    [InlineData("٠١٠١٢٣٤٥٦٧٨", "+201012345678")]
    [InlineData("0020 10 1234 5678", "+201012345678")]
    [InlineData("+966 50 123 4567", "+966501234567")]
    [InlineData("19019", "19019")]
    [InlineData("37022421", "37022421")]
    [InlineData("", null)]
    [InlineData("  ", null)]
    [InlineData("12", null)]
    [InlineData("call us", null)]
    [InlineData("0101234567890", null)]
    [InlineData("+1234", null)]
    [InlineData("19019\" onclick=\"x", null)]
    [InlineData("1+9019", null)]
    public void A_phone_number_knows_what_to_dial(string typed, string? dialed) => Assert.Equal(dialed, PhoneLine.Dial(typed));

    [Fact]
    public void The_numbers_the_site_came_with_can_be_dialed() => Assert.All(VisitPart.Default.Phones, p => Assert.NotNull(PhoneLine.Dial(p)));

    // ---- Colors and letters

    [Fact]
    public void The_site_starts_in_nile_teal() =>
        Assert.Equal(new Palette("#0b6170", "#f5b324", "#8c1040", "#f0f5f4", "#0b2427"), Palette.Default);

    [Fact]
    public void The_first_colors_are_fine_and_need_no_extra_styles()
    {
        Assert.Empty(Palette.Default.FindProblems());
        Assert.Null(Theme.Css(LookPart.Default, Language.English));
        Assert.Null(Theme.Css(LookPart.Default, Language.Arabic));
        Assert.Equal(("/img/logo/mark.svg", "/favicon.svg"), (Theme.Logo(LookPart.Default), Theme.Icon(LookPart.Default)));
    }

    [Fact]
    public void Contrast_is_measured_the_standard_way()
    {
        Assert.Equal(21, Rgb.Black.Contrast(Rgb.White), 3);
        Assert.Equal(1, Rgb.White.Contrast(Rgb.White), 3);
        Assert.Equal(4.54, Rgb.Parse("#767676").Contrast(Rgb.White), 2);
    }

    [Theory]
    [InlineData("main", "#ffd0d0", "color.too-light Main")]
    [InlineData("second", "#ffd0d0", "color.too-light Second")]
    [InlineData("ink", "#888888", "color.too-light Ink")]
    [InlineData("accent", "#553311", "color.too-dark Accent")]
    [InlineData("accent", "#4f9aa0", "color.too-close Accent")]
    [InlineData("soft", "#999999", "color.too-dark Soft")]
    [InlineData("main", "red", "color.invalid Main")]
    [InlineData("accent", "", "color.invalid Accent")]
    [InlineData("second", "#12345", "color.invalid Second")]
    [InlineData("soft", "#1234567", "color.invalid Soft")]
    [InlineData("ink", "#12345g", "color.invalid Ink")]
    [InlineData("ink", "#000;}", "color.invalid Ink")]
    public void Colors_that_make_the_site_hard_to_read_are_refused(string which, string color, string expected)
    {
        var palette = With(which, color);
        Assert.Contains(expected, palette.FindProblems().Select(e => $"{e.Code} {e.Field}"));
    }

    [Theory]
    [InlineData("#1b4d2b", "#ffd166", "#2b3a67", "#f4f4f4", "#111111")]
    [InlineData("#000000", "#ffffff", "#000000", "#ffffff", "#000000")]
    [InlineData("#5b2a86", "#ffb703", "#005f73", "#faf3dd", "#1d1d1d")]
    public void Other_readable_colors_are_fine(string main, string accent, string second, string soft, string ink)
    {
        var palette = new Palette(main, accent, second, soft, ink);

        Assert.Empty(palette.FindProblems());
        Assert.True(palette.FindMuted().Contrast(Rgb.Parse(soft)) >= Palette.Readable);
    }

    [Fact]
    public void Only_what_changed_gets_styles()
    {
        var css = Theme.Css(LookPart.Default with { Colors = With("main", "#1b4d2b") }, Language.English)!;

        Assert.StartsWith(":root{--main:#1b4d2b;--main-deep:", css);
        Assert.Contains("--border-picture:url(\"/theme/border.svg?v=", css);
        Assert.DoesNotContain("--bright", css);
        Assert.DoesNotContain("--second", css);
        Assert.DoesNotContain("--ink", css);

        var look = LookPart.Default with { TitleFont = "El Messiri", TextFont = "Cairo" };
        var letters = ":root{--display:\"El Messiri\",Georgia,serif;--display-weight:700;--body:\"Cairo\",\"Segoe UI\",sans-serif;}";
        Assert.Equal(letters, Theme.Css(look, Language.Arabic));
        Assert.Equal(letters, Theme.Css(look, Language.English));
        Assert.Equal("/fonts/elmessiri/elmessiri-arabic.woff2", Theme.TitleFontFile(look, Language.Arabic));
        Assert.Equal("/fonts/elmessiri/elmessiri-latin.woff2", Theme.TitleFontFile(look, Language.English));
    }

    [Fact]
    public void English_pages_can_have_letters_of_their_own()
    {
        var look = LookPart.Default with { EnglishTitleFont = "Fraunces", EnglishTextFont = "Lora" };

        // Arabic on an English page, such as a guest's name, takes the letters of the Arabic pages.
        Assert.Equal(":root{--display:\"Fraunces\",\"Rakkas\",Georgia,serif;--display-weight:600;--body:\"Lora\",\"Mada\",\"Segoe UI\",sans-serif;}",
            Theme.Css(look, Language.English));
        Assert.Null(Theme.Css(look, Language.Arabic));
        Assert.Equal("/fonts/fraunces/fraunces-latin.woff2", Theme.TitleFontFile(look, Language.English));
        Assert.Equal("/fonts/rakkas/rakkas-arabic.woff2", Theme.TitleFontFile(look, Language.Arabic));

        var both = look with { TitleFont = "Cairo", TextFont = "El Messiri" };
        Assert.Equal(":root{--display:\"Fraunces\",\"Cairo\",Georgia,serif;--display-weight:600;--body:\"Lora\",\"El Messiri\",\"Segoe UI\",sans-serif;}",
            Theme.Css(both, Language.English));
        Assert.Equal(":root{--display:\"Cairo\",Georgia,serif;--display-weight:700;--body:\"El Messiri\",\"Segoe UI\",sans-serif;}", Theme.Css(both, Language.Arabic));

        // English pages can also pick back the first letters while the Arabic ones change.
        Assert.Null(Theme.Css(LookPart.Default with { TitleFont = "Lalezar", EnglishTitleFont = "Rakkas" }, Language.English));
    }

    [Fact]
    public void A_look_saved_before_english_pages_had_letters_of_their_own_reads_the_same()
    {
        var look = LookPart.Default with { TitleFont = "Lalezar", TextFont = "Cairo" };
        var saved = JsonNode.Parse(JsonSerializer.Serialize(look))!.AsObject();
        saved.Remove(nameof(LookPart.EnglishTitleFont));
        saved.Remove(nameof(LookPart.EnglishTextFont));

        var read = JsonSerializer.Deserialize<LookPart>(saved.ToJsonString())!;
        Assert.Equal(look, read);
        Assert.Equal(("Lalezar", "Cairo"), (read.TitleFontFor(Language.English), read.TextFontFor(Language.English)));
    }

    [Fact]
    public void Drawn_pictures_follow_the_colors()
    {
        // The lotus is drawn in the second color and the water in the main one.
        const string svg = """<path fill="#8c1040"/><path fill="#6b0a30"/><path fill="#f5b324"/><path fill="#0b6170"/><path fill="#fff7fa"/>""";

        Assert.Equal(
            """<path fill="#1e3a6e"/><path fill="#172c54"/><path fill="#e9b23c"/><path fill="#a33a1f"/><path fill="#f2f3f6"/>""",
            Theme.Paint(svg, new Palette("#a33a1f", "#e9b23c", "#1e3a6e", "#ffffff", "#000000")));
    }

    [Fact]
    public void The_lighter_shades_follow_the_colors()
    {
        const string svg = """<path fill="#3fa79f"/><path fill="#cf1f5f"/><path fill="#fff7fa"/>""";
        var other = Palette.Default with { Main = "#1e3a6e", Second = "#a33a1f" };

        // The first colors keep their hand-picked lighter shades, and each one only changes with its own color.
        Assert.Equal(svg, Theme.Paint(svg, Palette.Default));
        Assert.Equal("""<path fill="#4c6eae"/><path fill="#cf1f5f"/><path fill="#fff7fa"/>""", Theme.Paint(svg, Palette.Default with { Main = "#1e3a6e" }));
        Assert.Equal("""<path fill="#4c6eae"/><path fill="#ef6e4c"/><path fill="#f9f3f2"/>""", Theme.Paint(svg, other));

        var css = Theme.Css(LookPart.Default with { Colors = other }, Language.English);
        Assert.Contains("--main-light:#4c6eae;", css);
        Assert.Contains("--second-light:#ef6e4c;--pale:#f9f3f2;", css);
    }

    private static Palette With(string which, string color) => which switch
    {
        "main" => Palette.Default with { Main = color },
        "accent" => Palette.Default with { Accent = color },
        "second" => Palette.Default with { Second = color },
        "soft" => Palette.Default with { Soft = color },
        _ => Palette.Default with { Ink = color }
    };

    // ---- Words

    [Fact]
    public void Every_part_of_the_site_has_words_that_exist()
    {
        Assert.Equal(Enum.GetValues<SitePart>(), PartWords.All.Keys.Order());
        Assert.All(PartWords.All.Keys, part => Assert.NotEmpty(_catalog.In(part)));
        Assert.All(PartWords.All.SelectMany(p => p.Value), w => Assert.Equal(w.CanBeEmpty, _catalog.Find(WordArea.Page, w.Key)!.CanBeEmpty));

        // A text that belongs to two parts would change on both pages at once.
        var keys = PartWords.All.SelectMany(p => p.Value).Select(w => w.Key).ToList();
        Assert.Equal(keys.Count, keys.Distinct().Count());
    }

    [Fact]
    public async Task Every_text_on_the_site_can_be_edited_and_saved()
    {
        Assert.True(_catalog.All.Count > 500);
        Assert.All(_catalog.All, w => Assert.True(w.Key.Length <= 400, w.Key));

        // Saving every text as it is changes nothing, so every text passes its own check.
        var edits = _catalog.All.Select(w => new WordEdit(w.Area, w.Key, w.English, w.Arabic)).ToList();
        Assert.True((await Admin().Send(new SaveWordsCommand(edits))).IsSuccess);
        Assert.Empty(_site.Current.Words);
    }

    [Theory]
    [InlineData("Open now, until {0}", "Open till {0}!", "")]
    [InlineData("Open now, until {0}", "{0} {0}", "")]
    [InlineData("Open now, until {0}", "Open now", "word.placeholders")]
    [InlineData("Open now, until {0}", "Open till {0} or {1}", "word.placeholders")]
    [InlineData("Open now, until {0}", "Open till {0} {", "word.placeholders")]
    [InlineData("Open now, until {0}", "Open till {{0}}", "word.placeholders")]
    [InlineData("Open now, until {0}", "Open till {0:N0}", "word.placeholders")]
    [InlineData("Our story", "Our {0}", "word.placeholders")]
    [InlineData("Our story", "   ", "word.required")]
    [InlineData("Our story", null, "word.required")]
    [InlineData("Downtown, Cairo", "  ", "")]
    [InlineData("Downtown, Cairo", null, "")]
    [InlineData("Our story", "<b>Bold</b>", "")]
    [InlineData("No text has this key", "x", "word.not-found")]
    public async Task A_text_that_would_break_a_page_is_refused(string key, string? typed, string expected)
    {
        var arabic = _catalog.Find(WordArea.Page, key)?.Arabic ?? "x";
        var result = await Admin().Send(new SaveWordsCommand([new WordEdit(WordArea.Page, key, typed, arabic)]));

        Assert.Equal(expected, result.IsSuccess ? "" : string.Join(" ", result.Errors.Select(e => e.Code)));
        Assert.Equal(expected == "" ? 1 : 0, _site.Saves);
    }

    [Fact]
    public async Task Problems_sit_next_to_the_text_and_language_they_belong_to()
    {
        var result = await Admin().Send(new SaveWordsCommand(
        [
            new WordEdit(WordArea.Page, "Our story", "Fine", ""),
            new WordEdit(WordArea.Page, "Visit us", new string('x', 1001), "تمام")
        ]));

        Assert.Equal(["word.required Words[0].Arabic", "word.too-long Words[1].English"], result.Errors.Select(e => $"{e.Code} {e.Field}"));
        Assert.Equal(0, _site.Saves);
    }

    [Fact]
    public async Task Only_texts_that_differ_are_kept()
    {
        var original = _catalog.Find(WordArea.Page, "Our story")!;

        await Admin().Send(new SaveWordsCommand([new WordEdit(WordArea.Page, "Our story", " How we began\r\nYears ago ", original.Arabic)]));
        Assert.Equal(new WordKey(WordArea.Page, "Our story", Language.English), _site.Current.Words.Keys.Single());
        Assert.Equal("How we began\nYears ago", _site.Current.Words.Values.Single());

        await Admin().Send(new SaveWordsCommand([new WordEdit(WordArea.Page, "Our story", "Our story", original.Arabic)]));
        Assert.Empty(_site.Current.Words);
    }

    [Fact]
    public async Task A_language_that_has_no_such_text_is_left_alone()
    {
        // English has no special form for "two dishes".
        await Admin().Send(new SaveWordsCommand([new WordEdit(WordArea.Count, "dish.two", "ignored", "طبقين اتنين")]));

        Assert.Equal(new WordKey(WordArea.Count, "dish.two", Language.Arabic), _site.Current.Words.Keys.Single());
    }

    [Fact]
    public async Task Words_can_be_found_in_either_language()
    {
        async Task<int> Found(string search, bool changed = false) => (await Admin().Send(new ListWordsQuery(search, changed, 1))).Value.Total;

        Assert.True(await Found("koshari") > 0);
        Assert.Equal(1, await Found("حكايتنا"));
        Assert.Equal(0, await Found("nothing like this"));
        Assert.Equal(0, await Found("", changed: true));

        await Admin().Send(new SaveWordsCommand([new WordEdit(WordArea.Page, "Our story", "How we began", "بدأنا إزاي")]));
        Assert.Equal(1, await Found("", changed: true));
        Assert.Equal(1, await Found("how we began"));
        Assert.Equal(1, await Found("حكايتنا"));

        // A page past the end shows the last one.
        Assert.NotEmpty((await Admin().Send(new ListWordsQuery(null, false, 9999))).Value.Items);
        Assert.Equal(1, (await Admin().Send(new ListWordsQuery(null, false, -5))).Value.Page);
    }

    [Fact]
    public async Task A_part_is_saved_with_its_words_or_not_at_all()
    {
        var words = _catalog.In(SitePart.Story).Select(w => new WordEdit(w.Area, w.Key, w.English, w.Arabic)).ToList();
        words[0] = words[0] with { English = "" };
        Assert.True((await Admin().Send(new SaveStoryCommand(false, "/img/a.jpg", null, words))).IsFailure);
        Assert.Equal((0, StoryPart.Default), (_site.Saves, _site.Current.Story));

        words[0] = words[0] with { English = "How we began" };
        Assert.True((await Admin().Send(new SaveStoryCommand(false, "/img/a.jpg", null, words))).IsSuccess);
        Assert.Equal((1, new StoryPart(false, "/img/a.jpg"), 1), (_site.Saves, _site.Current.Story, _site.Current.Words.Count));

        await Admin().Send(new ResetPartCommand(SitePart.Story));
        Assert.Equal((StoryPart.Default, 0), (_site.Current.Story, _site.Current.Words.Count));
    }
}
