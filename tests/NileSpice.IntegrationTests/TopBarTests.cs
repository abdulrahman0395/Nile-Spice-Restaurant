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
            var link = (await browser.Get(path)).Html.QuerySelector("a.account-link")!;
            Assert.Equal("/account/profile", link.GetAttribute("href"));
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

        var link = (await browser.Get("/")).Html.QuerySelector("a.account-link")!;
        Assert.Equal("Salma", link.QuerySelector("bdi")!.TextContent);
        Assert.Null(link.QuerySelector("img"));
        Assert.NotNull((await browser.Get("/account/profile")).Html.QuerySelector(".profile img"));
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
