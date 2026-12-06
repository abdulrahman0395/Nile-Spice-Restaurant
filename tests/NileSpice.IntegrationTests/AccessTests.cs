using Microsoft.EntityFrameworkCore;
using NileSpice.Domain.Users;

namespace NileSpice.IntegrationTests;

[Collection("site")]
public class AccessTests(Site site)
{
    private static readonly string[] LowestFirst = [Roles.Waiter, Roles.Chef, Roles.Host, Roles.Manager, Roles.Owner];

    // Columns: page, then what a visitor, customer, waiter, chef, host, manager and owner get.
    // "in" = sent to the sign-in page, "no" = not allowed, "ok" = opens.
    [Theory]
    [InlineData("/", "ok", "ok", "ok", "ok", "ok", "ok", "ok")]
    [InlineData("/menu", "ok", "ok", "ok", "ok", "ok", "ok", "ok")]
    [InlineData("/account/profile", "in", "ok", "ok", "ok", "ok", "ok", "ok")]
    [InlineData("/account/password", "in", "ok", "ok", "ok", "ok", "ok", "ok")]
    [InlineData("/account/phone", "in", "ok", "ok", "ok", "ok", "ok", "ok")]
    [InlineData("/staff", "in", "no", "ok", "ok", "ok", "ok", "ok")]
    [InlineData("/book", "ok", "ok", "ok", "ok", "ok", "ok", "ok")]
    [InlineData("/bookings", "in", "no", "ok", "no", "ok", "ok", "ok")]
    [InlineData("/account/bookings", "in", "ok", "no", "no", "no", "no", "no")]
    [InlineData("/team", "in", "no", "ok", "ok", "ok", "ok", "ok")]
    [InlineData("/team/{waiter}", "in", "no", "no", "no", "no", "ok", "ok")]
    [InlineData("/team/add", "in", "no", "no", "no", "no", "ok", "ok")]
    [InlineData("/team/{waiter}/edit", "in", "no", "no", "no", "no", "ok", "ok")]
    [InlineData("/menu/add", "in", "no", "no", "ok", "no", "ok", "ok")]
    [InlineData("/menu/1/edit", "in", "no", "no", "ok", "no", "ok", "ok")]
    [InlineData("/menu/courses", "in", "no", "no", "ok", "no", "ok", "ok")]
    [InlineData("/menu/courses/1/edit", "in", "no", "no", "ok", "no", "ok", "ok")]
    [InlineData("/dashboard", "in", "no", "no", "no", "no", "ok", "ok")]
    [InlineData("/dashboard/users", "in", "no", "no", "no", "no", "ok", "ok")]
    [InlineData("/dashboard/users/{waiter}", "in", "no", "no", "no", "no", "ok", "ok")]
    [InlineData("/dashboard/activity", "in", "no", "no", "no", "no", "no", "ok")]
    [InlineData("/dashboard/users/add", "in", "no", "no", "no", "no", "no", "ok")]
    [InlineData("/dashboard/users/{waiter}/edit", "in", "no", "no", "no", "no", "no", "ok")]
    [InlineData("/credits", "ok", "ok", "ok", "ok", "ok", "ok", "ok")]
    [InlineData("/reviews", "ok", "ok", "ok", "ok", "ok", "ok", "ok")]
    [InlineData("/menu/1/reviews", "ok", "ok", "ok", "ok", "ok", "ok", "ok")]
    [InlineData("/site", "in", "no", "no", "no", "no", "ok", "ok")]
    [InlineData("/site/welcome", "in", "no", "no", "no", "no", "ok", "ok")]
    [InlineData("/site/dishes", "in", "no", "no", "no", "no", "ok", "ok")]
    [InlineData("/site/story", "in", "no", "no", "no", "no", "ok", "ok")]
    [InlineData("/site/visit", "in", "no", "no", "no", "no", "ok", "ok")]
    [InlineData("/site/hours", "in", "no", "no", "no", "no", "ok", "ok")]
    [InlineData("/site/look", "in", "no", "no", "no", "no", "no", "ok")]
    [InlineData("/site/footer", "in", "no", "no", "no", "no", "ok", "ok")]
    [InlineData("/site/emails", "in", "no", "no", "no", "no", "ok", "ok")]
    [InlineData("/site/words", "in", "no", "no", "no", "no", "ok", "ok")]
    [InlineData("/site/tables", "in", "no", "no", "no", "no", "ok", "ok")]
    [InlineData("/site/tables?place=1", "in", "no", "no", "no", "no", "ok", "ok")]
    [InlineData("/site/words/edit?area=Page&key=Our%20story", "in", "no", "no", "no", "no", "ok", "ok")]
    [InlineData("/site/words/edit?area=Page&key=Nile%20%26%20Spice", "in", "no", "no", "no", "no", "404 ", "ok")]
    public async Task Each_page_opens_only_for_the_right_people(
        string path, string visitor, string customer, string waiter, string chef, string host, string manager, string owner)
    {
        path = await site.Link(path);
        List<string> outcomes = [Describe(await site.Open().Get(path)), Describe(await (await site.OpenAsCustomer()).Get(path))];
        foreach (var role in LowestFirst) outcomes.Add(Describe(await (await site.OpenAsStaff(role)).Get(path)));

        Assert.Equal([visitor, customer, waiter, chef, host, manager, owner], outcomes);
    }

    // Each form, and who on the staff may not send it besides waiters.
    [Theory]
    [InlineData("/menu/add", Roles.Host)]
    [InlineData("/menu/1/edit", Roles.Host)]
    [InlineData("/menu/1/delete", Roles.Host, Roles.Chef)]
    [InlineData("/menu/courses", Roles.Host)]
    [InlineData("/menu/courses/1/edit", Roles.Host)]
    [InlineData("/menu/courses/1/move", Roles.Host)]
    [InlineData("/menu/courses/5/delete", Roles.Host)]
    [InlineData("/team/add", Roles.Host, Roles.Chef)]
    [InlineData("/team/{manager}/edit", Roles.Host, Roles.Chef)]
    [InlineData("/team/{manager}/delete", Roles.Host, Roles.Chef)]
    [InlineData("/dashboard/users/add", Roles.Host, Roles.Chef, Roles.Manager)]
    [InlineData("/dashboard/users/{manager}/edit", Roles.Host, Roles.Chef, Roles.Manager)]
    [InlineData("/dashboard/users/{manager}/role", Roles.Host, Roles.Chef)]
    [InlineData("/dashboard/users/{manager}/lock", Roles.Host, Roles.Chef)]
    [InlineData("/dashboard/users/{manager}/unlock", Roles.Host, Roles.Chef)]
    [InlineData("/dashboard/users/{manager}/delete", Roles.Host, Roles.Chef, Roles.Manager)]
    [InlineData("/site/welcome", Roles.Host, Roles.Chef)]
    [InlineData("/site/dishes", Roles.Host, Roles.Chef)]
    [InlineData("/site/story", Roles.Host, Roles.Chef)]
    [InlineData("/site/visit", Roles.Host, Roles.Chef)]
    [InlineData("/site/hours", Roles.Host, Roles.Chef)]
    [InlineData("/site/look", Roles.Host, Roles.Chef, Roles.Manager)]
    [InlineData("/site/footer", Roles.Host, Roles.Chef)]
    [InlineData("/site/emails", Roles.Host, Roles.Chef)]
    [InlineData("/site/tables/add", Roles.Host, Roles.Chef)]
    [InlineData("/site/tables/1/edit", Roles.Host, Roles.Chef)]
    [InlineData("/site/tables/1/move", Roles.Host, Roles.Chef)]
    [InlineData("/site/tables/1/remove", Roles.Host, Roles.Chef)]
    [InlineData("/site/reset", Roles.Host, Roles.Chef)]
    [InlineData("/site/words/edit", Roles.Host, Roles.Chef)]
    [InlineData("/site/words/reset", Roles.Host, Roles.Chef)]
    public async Task Staff_forms_refuse_whoever_may_not_send_them(string action, params string[] alsoRefused)
    {
        action = await site.Link(action);
        (string, string)[] fields =
        [
            ("NameEn", "Hacked"), ("IngredientsEn", "Hacked"), ("Price", "1"), ("CourseId", "2"), ("Photo", "/x.jpg"),
            ("FullName", "Hacked"), ("Email", "hacked@nilespice.test"), ("BirthDate", "2000-01-01"),
            ("Password", "hacked-hacked"), ("ConfirmPassword", "hacked-hacked"), ("Role", Roles.Owner),
            ("part", "Story"), ("area", "Page"), ("key", "Our story"), ("English", "Hacked"), ("Arabic", "Hacked"),
            ("Kind", "Room"), ("Seats", "4"), ("Number", "50"), ("X", "500"), ("Y", "400")
        ];

        Assert.Equal("in", Describe(await site.Open().Send("/", action, fields)));
        Assert.Equal("no", Describe(await (await site.OpenAsCustomer()).Send("/", action, fields)));
        foreach (var role in alsoRefused.Prepend(Roles.Waiter))
        {
            Assert.Equal((role, "no"), (role, Describe(await (await site.OpenAsStaff(role)).Send("/", action, fields))));
        }

        Assert.Equal(["Starters", "Main dishes", "Desserts", "Drinks"], await site.Db(db => db.Courses.OrderBy(c => c.Position).Select(c => c.Name.English).ToListAsync()));
        Assert.True(await site.Db(db => db.Dishes.AnyAsync(d => d.Id == 1)));
        Assert.True(await site.Db(db => db.Users.AnyAsync(u => u.Email == Site.Manager)));
        Assert.False(await site.Db(db => db.Users.AnyAsync(u => u.FullName == "Hacked")));
        Assert.False(await site.Db(db => db.Dishes.AnyAsync(d => d.Photo == "/x.jpg")));
        Assert.False(await site.Db(db => db.SiteParts.AnyAsync()));
        Assert.False(await site.Db(db => db.SiteWords.AnyAsync()));
        Assert.Equal(14, await site.Db(db => db.Places.CountAsync()));
        Assert.False(await site.Db(db => db.Places.AnyAsync(p => p.Number == 50 || p.X == 500 || p.RemovedAt != null)));
        Assert.Equal(["Waiter"], await site.RolesOf(Site.Waiter));
        Assert.Equal(["Manager"], await site.RolesOf(Site.Manager));
        Assert.False(await site.Db(db => db.Users.AnyAsync(u => u.Email == Site.Manager && u.LockoutEnd != null)));
    }

    [Fact]
    public async Task Only_those_who_edit_the_site_can_use_a_link_as_their_photo()
    {
        Assert.Equal("in", Describe(await site.Open().Send("/", "/account/photo/link", ("Photo", "/img/a.jpg"))));
        Assert.Equal("in", Describe(await site.Open().Send("/", "/account/photo", ("Photo", "/img/a.jpg"))));
        Assert.Equal("in", Describe(await site.Open().Send("/", "/account/photo/delete")));
        Assert.Equal("in", Describe(await site.Open().Send("/", "/account/phone", ("Phone", "01012345678"))));
        Assert.Equal("no", Describe(await (await site.OpenAsCustomer()).Send("/", "/account/photo/link", ("Photo", "/img/a.jpg"))));
        Assert.Equal("no", Describe(await (await site.OpenAsWaiter()).Send("/", "/account/photo/link", ("Photo", "/img/a.jpg"))));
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
        var page = await site.Open().SendRaw("/account/sign-in", ("Login", Site.Owner), ("Password", Site.OwnerPassword));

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
