using Microsoft.EntityFrameworkCore;

namespace NileSpice.IntegrationTests;

[Collection("site")]
public class TopBarTests(Site site) : IAsyncLifetime
{
    public Task InitializeAsync() => Task.CompletedTask;

    // The tests share one site, so the people made here are removed.
    public Task DisposeAsync() => site.Db(db => db.Users.Where(u => u.Email!.EndsWith("@topbar.test")).ExecuteDeleteAsync());

    private const string Photo = "https://example.test/me.jpg";

    [Theory]
    [InlineData("en", "")]
    [InlineData("ar", Photo)]
    public async Task It_shows_the_first_name_and_photo_of_whoever_is_signed_in(string language, string photo)
    {
        var browser = site.Open(language);
        Assert.Empty((await browser.Get("/")).Html.QuerySelectorAll(".account-link"));

        await AddEmployee(browser, "Salma<b> Adel</b>", photo);

        foreach (var path in new[] { "/", "/menu", "/account/profile", "/nothing-here" })
        {
            var menu = (await browser.Get(path)).Html.QuerySelector(".account-menu")!;
            var link = menu.QuerySelector("summary.account-link")!;
            Assert.Equal(
                [("/account/profile", language == "ar" ? "حسابي" : "Profile"), ("/account/sign-out", language == "ar" ? "اخرج من الحساب" : "Sign out")],
                menu.QuerySelectorAll(".account-menu__list a, .account-menu__list form")
                    .Select(e => (e.GetAttribute("href") ?? e.GetAttribute("action"), e.TextContent.Trim())));
            Assert.Equal("Salma<b>", link.QuerySelector("bdi")!.TextContent);
            Assert.DoesNotContain("Adel", link.TextContent);
            Assert.Equal("S", link.QuerySelector(".avatar > span")!.TextContent);
            Assert.Equal(photo.Length == 0 ? null : photo, link.QuerySelector("img")?.GetAttribute("src"));
        }
    }

    [Fact]
    public async Task A_very_long_photo_link_stays_out_of_the_cookie()
    {
        var browser = site.Open();
        await AddEmployee(browser, "Salma Adel", Photo + "?" + new string('x', 500));

        var link = (await browser.Get("/")).Html.QuerySelector(".account-link")!;
        Assert.Equal("Salma", link.QuerySelector("bdi")!.TextContent);
        Assert.Null(link.QuerySelector("img"));
        Assert.NotNull((await browser.Get("/account/profile")).Html.QuerySelector(".profile img"));
    }

    [Fact]
    public async Task The_menu_under_the_name_signs_out_from_any_page()
    {
        var browser = site.Open();
        await AddEmployee(browser, "Salma Adel", "");

        var signedOut = await browser.Press("/menu", "Sign out");
        Assert.Equal("/", signedOut.Location);
        Assert.Empty((await browser.Get("/")).Html.QuerySelectorAll(".account-menu"));
        Assert.StartsWith("/account/sign-in", (await browser.Get("/account/profile")).Location);
    }

    [Fact]
    public async Task Customers_also_find_their_bookings_under_their_name()
    {
        var customer = await site.OpenAsCustomer();
        var menu = (await customer.Get("/menu")).Html.QuerySelector(".account-menu__list")!;
        Assert.Equal(
            [("/account/profile", "Profile"), ("/account/bookings", "Your bookings"), ("/account/sign-out", "Sign out")],
            menu.QuerySelectorAll("a, form").Select(e => (e.GetAttribute("href") ?? e.GetAttribute("action"), e.TextContent.Trim())));
        Assert.Equal("page", (await customer.Get("/account/bookings")).Html.QuerySelector(".account-menu__list a[href='/account/bookings']")!.GetAttribute("aria-current"));
    }

    // Only admins may use a link, so an admin makes the account.
    private async Task AddEmployee(Browser browser, string name, string photo)
    {
        var email = $"{Guid.NewGuid():N}@topbar.test";
        var added = await (await site.OpenAsAdmin()).Send("/team/add", ("FullName", name), ("Email", email), ("BirthDate", "1999-05-30"),
            ("Password", "correct horse"), ("ConfirmPassword", "correct horse"), ("Photo", photo));
        Assert.Equal("/team", added.Location);
        await browser.SignIn(email, "correct horse");
    }
}
