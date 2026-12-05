using Microsoft.EntityFrameworkCore;

namespace NileSpice.IntegrationTests;

[Collection("site")]
public class AccessTests(Site site)
{
    // Columns: page, then what a visitor, customer, employee and admin get.
    // "in" = sent to the sign-in page, "no" = not allowed, "ok" = opens.
    [Theory]
    [InlineData("/", "ok", "ok", "ok", "ok")]
    [InlineData("/menu", "ok", "ok", "ok", "ok")]
    [InlineData("/account/profile", "in", "ok", "ok", "ok")]
    [InlineData("/account/password", "in", "ok", "ok", "ok")]
    [InlineData("/account/phone", "in", "ok", "ok", "ok")]
    [InlineData("/staff", "in", "no", "ok", "ok")]
    [InlineData("/book", "ok", "ok", "ok", "ok")]
    [InlineData("/bookings", "in", "no", "ok", "ok")]
    [InlineData("/account/bookings", "in", "ok", "no", "no")]
    [InlineData("/team", "in", "no", "ok", "ok")]
    [InlineData("/team/2", "in", "no", "no", "ok")]
    [InlineData("/team/add", "in", "no", "no", "ok")]
    [InlineData("/team/2/edit", "in", "no", "no", "ok")]
    [InlineData("/menu/add", "in", "no", "no", "ok")]
    [InlineData("/menu/1/edit", "in", "no", "no", "ok")]
    [InlineData("/menu/courses", "in", "no", "no", "ok")]
    [InlineData("/menu/courses/1/edit", "in", "no", "no", "ok")]
    [InlineData("/dashboard", "in", "no", "no", "ok")]
    [InlineData("/dashboard/users", "in", "no", "no", "ok")]
    [InlineData("/dashboard/users/2", "in", "no", "no", "ok")]
    [InlineData("/dashboard/activity", "in", "no", "no", "ok")]
    [InlineData("/dashboard/users/add", "in", "no", "no", "ok")]
    [InlineData("/dashboard/users/2/edit", "in", "no", "no", "ok")]
    [InlineData("/credits", "ok", "ok", "ok", "ok")]
    [InlineData("/reviews", "ok", "ok", "ok", "ok")]
    [InlineData("/menu/1/reviews", "ok", "ok", "ok", "ok")]
    [InlineData("/site", "in", "no", "no", "ok")]
    [InlineData("/site/welcome", "in", "no", "no", "ok")]
    [InlineData("/site/dishes", "in", "no", "no", "ok")]
    [InlineData("/site/story", "in", "no", "no", "ok")]
    [InlineData("/site/visit", "in", "no", "no", "ok")]
    [InlineData("/site/hours", "in", "no", "no", "ok")]
    [InlineData("/site/look", "in", "no", "no", "ok")]
    [InlineData("/site/footer", "in", "no", "no", "ok")]
    [InlineData("/site/emails", "in", "no", "no", "ok")]
    [InlineData("/site/words", "in", "no", "no", "ok")]
    [InlineData("/site/tables", "in", "no", "no", "ok")]
    [InlineData("/site/tables?place=1", "in", "no", "no", "ok")]
    [InlineData("/site/words/edit?area=Page&key=Our%20story", "in", "no", "no", "ok")]
    public async Task Each_page_opens_only_for_the_right_people(string path, string visitor, string customer, string employee, string admin)
    {
        Assert.Equal(visitor, await Outcome(site.Open(), path));
        Assert.Equal(customer, await Outcome(await site.OpenAsCustomer(), path));
        Assert.Equal(employee, await Outcome(await site.OpenAsEmployee(), path));
        Assert.Equal(admin, await Outcome(await site.OpenAsAdmin(), path));

        static async Task<string> Outcome(Browser browser, string path)
        {
            var page = await browser.Get(path);
            return Describe(page);
        }
    }

    [Theory]
    [InlineData("/menu/add")]
    [InlineData("/menu/1/edit")]
    [InlineData("/menu/1/delete")]
    [InlineData("/menu/courses")]
    [InlineData("/menu/courses/1/edit")]
    [InlineData("/menu/courses/1/move")]
    [InlineData("/menu/courses/5/delete")]
    [InlineData("/team/add")]
    [InlineData("/team/2/edit")]
    [InlineData("/team/2/delete")]
    [InlineData("/dashboard/users/add")]
    [InlineData("/dashboard/users/2/edit")]
    [InlineData("/dashboard/users/2/role")]
    [InlineData("/dashboard/users/2/lock")]
    [InlineData("/dashboard/users/2/unlock")]
    [InlineData("/dashboard/users/2/delete")]
    [InlineData("/site/welcome")]
    [InlineData("/site/dishes")]
    [InlineData("/site/story")]
    [InlineData("/site/visit")]
    [InlineData("/site/hours")]
    [InlineData("/site/look")]
    [InlineData("/site/footer")]
    [InlineData("/site/emails")]
    [InlineData("/site/tables/add")]
    [InlineData("/site/tables/1/edit")]
    [InlineData("/site/tables/1/move")]
    [InlineData("/site/tables/1/remove")]
    [InlineData("/site/reset")]
    [InlineData("/site/words/edit")]
    [InlineData("/site/words/reset")]
    public async Task Only_an_admin_can_send_the_staff_forms(string action)
    {
        (string, string)[] fields =
        [
            ("NameEn", "Hacked"), ("IngredientsEn", "Hacked"), ("Price", "1"), ("CourseId", "2"), ("Photo", "/x.jpg"),
            ("FullName", "Hacked"), ("Email", "hacked@nilespice.test"), ("BirthDate", "2000-01-01"),
            ("Password", "hacked-hacked"), ("ConfirmPassword", "hacked-hacked"), ("Role", "Admin"),
            ("part", "Story"), ("area", "Page"), ("key", "Our story"), ("English", "Hacked"), ("Arabic", "Hacked"),
            ("Kind", "Room"), ("Seats", "4"), ("Number", "50"), ("X", "500"), ("Y", "400")
        ];

        Assert.Equal("in", Describe(await site.Open().Send("/", action, fields)));
        Assert.Equal("no", Describe(await (await site.OpenAsCustomer()).Send("/", action, fields)));
        Assert.Equal("no", Describe(await (await site.OpenAsEmployee()).Send("/", action, fields)));

        Assert.Equal(["Starters", "Main dishes", "Desserts", "Drinks"], await site.Db(db => db.Courses.OrderBy(c => c.Position).Select(c => c.Name.English).ToListAsync()));
        Assert.True(await site.Db(db => db.Dishes.AnyAsync(d => d.Id == 1)));
        Assert.True(await site.Db(db => db.Users.AnyAsync(u => u.Id == 2)));
        Assert.False(await site.Db(db => db.Users.AnyAsync(u => u.FullName == "Hacked")));
        Assert.False(await site.Db(db => db.Dishes.AnyAsync(d => d.Photo == "/x.jpg")));
        Assert.False(await site.Db(db => db.SiteParts.AnyAsync()));
        Assert.False(await site.Db(db => db.SiteWords.AnyAsync()));
        Assert.Equal(14, await site.Db(db => db.Places.CountAsync()));
        Assert.False(await site.Db(db => db.Places.AnyAsync(p => p.Number == 50 || p.X == 500 || p.RemovedAt != null)));
        Assert.Equal(["Employee"], await site.RolesOf(Site.Employee));
        Assert.False(await site.Db(db => db.Users.AnyAsync(u => u.Id == 2 && u.LockoutEnd != null)));
    }

    [Fact]
    public async Task Only_an_admin_can_use_a_link_as_their_photo()
    {
        Assert.Equal("in", Describe(await site.Open().Send("/", "/account/photo/link", ("Photo", "/img/a.jpg"))));
        Assert.Equal("in", Describe(await site.Open().Send("/", "/account/photo", ("Photo", "/img/a.jpg"))));
        Assert.Equal("in", Describe(await site.Open().Send("/", "/account/photo/delete")));
        Assert.Equal("in", Describe(await site.Open().Send("/", "/account/phone", ("Phone", "01012345678"))));
        Assert.Equal("no", Describe(await (await site.OpenAsCustomer()).Send("/", "/account/photo/link", ("Photo", "/img/a.jpg"))));
        Assert.Equal("no", Describe(await (await site.OpenAsEmployee()).Send("/", "/account/photo/link", ("Photo", "/img/a.jpg"))));
        Assert.False(await site.Db(db => db.Users.AnyAsync(u => u.Photo == "/img/a.jpg")));
    }

    [Theory]
    [InlineData("en")]
    [InlineData("ar")]
    public async Task The_map_link_opens_the_restaurants_exact_place(string language)
    {
        var link = (await site.Open(language).Get("/")).Html.QuerySelector("a[href*='google.com/maps']")!.GetAttribute("href")!;

        Assert.StartsWith("https://www.google.com/maps/place/42+El+Tahrir", link);
        Assert.Contains("/@30.0445321,31.2344156,17z/", link);
        Assert.Contains("!1s0x145840c634eea563:0xa79a7eaabb50830d!8m2!3d30.0445275!4d31.2369905", link);
    }

    [Theory]
    [InlineData("/Admin")]
    [InlineData("/Admin/ShowEmployees")]
    [InlineData("/Employee")]
    [InlineData("/Customer")]
    public async Task The_old_open_admin_addresses_are_gone(string path) => Assert.Equal(404, (await site.Open().Get(path)).Code);

    [Fact]
    public async Task A_form_without_its_secret_token_is_refused()
    {
        var page = await site.Open().SendRaw("/account/sign-in", ("Login", Site.Admin), ("Password", Site.AdminPassword));

        Assert.Equal(400, page.Code);
        Assert.Equal("That didn't work", page.Heading);
    }

    [Fact]
    public async Task Not_allowed_and_not_found_have_their_own_pages()
    {
        var customer = await site.OpenAsCustomer();
        var denied = await customer.Get("/account/denied");

        Assert.Equal((403, "You can't open this page"), (denied.Code, denied.Heading));
        Assert.Equal((404, "Page not found"), await Both(customer.Get("/menu/nothing-here")));

        static async Task<(int, string)> Both(Task<Page> page) => ((await page).Code, (await page).Heading);
    }

    private static string Describe(Page page) => page switch
    {
        { Code: 200 } => "ok",
        { Location: { } to } when to.StartsWith("/account/sign-in?returnUrl=") => "in",
        { Location: { } to } when to.StartsWith("/account/denied") => "no",
        _ => $"{page.Code} {page.Location}"
    };
}
