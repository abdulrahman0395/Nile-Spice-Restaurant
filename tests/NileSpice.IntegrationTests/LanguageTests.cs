using System.Text.RegularExpressions;
using AngleSharp.Dom;
using NileSpice.Domain.Users;

namespace NileSpice.IntegrationTests;

[Collection("site")]
public partial class LanguageTests(Site site)
{
    [Fact]
    public async Task The_browser_language_is_the_starting_point()
    {
        Assert.Equal(("en", "ltr"), await LanguageOf(site.Open("en")));
        Assert.Equal(("ar", "rtl"), await LanguageOf(site.Open("ar-EG")));
        Assert.Equal(("en", "ltr"), await LanguageOf(site.Open("fr")));
    }

    [Fact]
    public async Task The_toggle_switches_both_ways_and_is_remembered()
    {
        var browser = site.Open("en");

        Assert.Equal("/menu?x=1", (await browser.Press("/menu?x=1", "ع")).Location);
        Assert.Equal(("ar", "rtl"), await LanguageOf(browser));

        await browser.Press("/", "EN");
        Assert.Equal(("en", "ltr"), await LanguageOf(browser));
    }

    [Theory]
    [InlineData("https://evil.example")]
    [InlineData("//evil.example")]
    [InlineData("")]
    public async Task The_toggle_never_leaves_the_site(string returnUrl) =>
        Assert.Equal("/", (await site.Open().Send("/", "/language", ("language", "ar"), ("returnUrl", returnUrl))).Location);

    [Fact]
    public async Task An_unknown_language_changes_nothing()
    {
        var browser = site.Open("en");
        await browser.Send("/", "/language", ("language", "xx"), ("returnUrl", "/"));
        Assert.Equal(("en", "ltr"), await LanguageOf(browser));
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/menu")]
    [InlineData("/account/sign-in")]
    [InlineData("/account/register")]
    [InlineData("/account/forgot-password")]
    [InlineData("/account/reset-password")]
    [InlineData("/account/denied")]
    [InlineData("/not-a-page")]
    [InlineData("/staff")]
    [InlineData("/team")]
    [InlineData("/team/{manager}")]
    [InlineData("/team/add")]
    [InlineData("/team/{manager}/edit")]
    [InlineData("/reviews")]
    [InlineData("/menu/1/reviews")]
    [InlineData("/menu/add")]
    [InlineData("/menu/1/edit")]
    [InlineData("/menu/courses")]
    [InlineData("/menu/courses/1/edit")]
    [InlineData("/account/phone")]
    [InlineData("/account/profile")]
    [InlineData("/account/password")]
    [InlineData("/dashboard")]
    [InlineData("/dashboard/users")]
    [InlineData("/dashboard/users/{owner}")]
    [InlineData("/dashboard/users/{manager}")]
    [InlineData("/dashboard/activity")]
    [InlineData("/dashboard/activity?q=nothing-like-this")]
    [InlineData("/dashboard/users/add")]
    [InlineData("/dashboard/users/{manager}/edit")]
    [InlineData("/site")]
    [InlineData("/site/welcome")]
    [InlineData("/site/dishes")]
    [InlineData("/site/story")]
    [InlineData("/site/visit")]
    [InlineData("/site/hours")]
    [InlineData("/site/look")]
    [InlineData("/site/footer")]
    [InlineData("/site/emails")]
    [InlineData("/site/booking-emails")]
    [InlineData("/site/booking-emails/booked")]
    [InlineData("/site/booking-emails/reminder")]
    [InlineData("/site/booking-emails/cancelled")]
    [InlineData("/site/booking-emails/restaurant-cancelled")]
    [InlineData("/site/booking-emails/nobody-came")]
    [InlineData("/site/words")]
    [InlineData("/site/words/edit?area=Message&key=word.placeholders")]
    [InlineData("/site/tables")]
    [InlineData("/site/tables?place=1")]
    [InlineData("/site/tables?place=14")]
    [InlineData("/book")]
    [InlineData("/book?guests=14")]
    [InlineData("/bookings")]
    [InlineData("/credits")]
    public async Task Arabic_pages_have_no_English_left(string path)
    {
        var browser = path.StartsWith("/account/") && path is not ("/account/profile" or "/account/phone" or "/account/password") ? site.Open("ar") : await site.OpenAsOwner();
        await browser.Send("/", "/language", ("language", "ar"), ("returnUrl", "/"));

        Assert.Empty(EnglishOn(await browser.Get(await site.Link(path))));
    }

    [Theory]
    [InlineData(Roles.Manager, "/staff")]
    [InlineData(Roles.Manager, "/site")]
    [InlineData(Roles.Manager, "/team")]
    [InlineData(Roles.Manager, "/team/add")]
    [InlineData(Roles.Manager, "/dashboard")]
    [InlineData(Roles.Manager, "/dashboard/users/{owner}")]
    [InlineData(Roles.Manager, "/dashboard/users/{chef}")]
    [InlineData(Roles.Chef, "/staff")]
    [InlineData(Roles.Chef, "/menu/1/edit")]
    [InlineData(Roles.Host, "/staff")]
    [InlineData(Roles.Host, "/bookings")]
    [InlineData(Roles.Waiter, "/staff")]
    [InlineData(Roles.Waiter, "/team")]
    public async Task Arabic_pages_have_no_English_left_for_the_rest_of_the_staff(string role, string path)
    {
        var browser = await site.OpenAsStaff(role);
        await browser.Send("/", "/language", ("language", "ar"), ("returnUrl", "/"));

        Assert.Empty(EnglishOn(await browser.Get(await site.Link(path))));
    }

    /// <summary>The English words left on an Arabic page, leaving out names, addresses and what <paramref name="allowed"/> lists, like booking numbers.</summary>
    public static string[] EnglishOn(Page page, params string[] allowed)
    {
        Assert.Equal("rtl", page.Html.DocumentElement.GetAttribute("dir"));

        foreach (var hidden in page.Html.QuerySelectorAll("script, style, bdi, input, textarea, [lang=en]")) hidden.Remove();
        var attributes = page.Html.QuerySelectorAll("[placeholder], [aria-label], [alt], [data-confirm], [data-confirm-text], [data-confirm-button], [data-too-big], [title]")
            .SelectMany(e => new[] { "placeholder", "aria-label", "alt", "data-confirm", "data-confirm-text", "data-confirm-button", "data-too-big", "title" }.Select(e.GetAttribute));
        var text = string.Join(' ', attributes.Append(page.Text).Append(page.Html.Title));
        text = allowed.Aggregate(PeopleAndNames().Replace(text, ""), (left, word) => left.Replace(word, ""));

        return [.. EnglishWord().Matches(text).Select(m => m.Value)];
    }

    [Fact]
    public async Task Form_messages_are_in_Arabic()
    {
        var page = await site.Open("ar").Send("/account/register", ("FullName", ""), ("Email", "nope"), ("Password", "short"), ("ConfirmPassword", "x"));
        Assert.Equal(5, page.Errors.Length);
        Assert.All(page.Errors, e => Assert.DoesNotMatch("[A-Za-z]", e));

        var failed = await site.Open("ar").SignIn(Site.Owner, "wrong-password");
        Assert.Equal(["الإيميل أو رقم الموبايل أو الباسورد غلط."], failed.Errors);
    }

    [Fact]
    public async Task Numbers_are_read_the_same_in_both_languages()
    {
        var admin = await site.OpenAsOwner();
        await admin.Send("/", "/language", ("language", "ar"), ("returnUrl", "/"));

        var saved = await admin.Send("/menu/add", ("NameEn", "Number test"), ("NameAr", "اختبار"), ("IngredientsEn", "x"),
            ("Price", "45"), ("CourseId", "2"), ("Photo", "/img/a.jpg"));

        Assert.Equal("/menu", saved.Location);
        Assert.Contains("٤٥ ج.م", (await admin.Get("/menu")).Text);
        Assert.Equal(1, await site.RemoveDish("Number test"));
    }

    private static async Task<(string?, string?)> LanguageOf(Browser browser)
    {
        var html = (await browser.Get("/")).Html.DocumentElement;
        return (html.GetAttribute("lang"), html.GetAttribute("dir"));
    }

    // Sample people, the designer's name, a file name and the start of a web address stay as they are.
    [GeneratedRegex(@"PNG|Demo Admin|Mariam Adel|Youssef Nabil|Salma Fathy|Omar Saeed|Abdulrahman Anwar|README\.md|https|English|\S+@\S+")]
    private static partial Regex PeopleAndNames();

    [GeneratedRegex("[A-Za-z]{2,}")]
    private static partial Regex EnglishWord();
}
