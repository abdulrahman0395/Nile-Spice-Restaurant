using Microsoft.EntityFrameworkCore;
using NileSpice.Domain.Activities;

namespace NileSpice.IntegrationTests;

[Collection("site")]
public class CourseTests(Site site) : IAsyncLifetime
{
    public Task InitializeAsync() => Task.CompletedTask;

    // The tests share one site, so each leaves the four courses as they were.
    public async Task DisposeAsync()
    {
        await site.Db(db => db.Dishes.Where(d => d.CourseId > 4).ExecuteDeleteAsync());
        await site.Db(db => db.Courses.Where(c => c.Id > 4).ExecuteDeleteAsync());
        await site.Db(db => db.Courses.ExecuteUpdateAsync(set => set.SetProperty(c => c.Position, c => c.Id)));
    }

    [Fact]
    public async Task An_admin_adds_a_course_and_it_shows_once_it_has_a_dish()
    {
        var admin = await site.OpenAsAdmin();

        Assert.Equal("/menu/courses", (await Add(admin, "Grills", "المشويات")).Location);
        Assert.Contains("Grills added. It shows on the menu once it has a dish.", (await admin.Get("/menu/courses")).Text);
        Assert.Equal(["Starters", "Main dishes", "Desserts", "Drinks", "Grills"], await Names(admin, "/menu/courses", ".course-row h2"));
        Assert.DoesNotContain("Grills", await Names(site.Open(), "/menu", "[data-menu] h2"));

        var form = await admin.Get("/menu/add");
        Assert.Equal(["Choose a course", "Starters", "Main dishes", "Desserts", "Drinks", "Grills"], form.Html.QuerySelectorAll("#CourseId option").Select(o => o.TextContent));

        var id = await IdOf("Grills");
        await admin.Send("/menu/add", Dish("Kebab", id));
        Assert.Equal(["Starters", "Main dishes", "Desserts", "Drinks", "Grills"], await Names(site.Open(), "/menu", "[data-menu] h2"));
        Assert.Equal("المشويات", (await Names(site.Open("ar"), "/menu", "[data-menu] h2")).Last());
        Assert.Equal(["Kebab"], await Names(site.Open(), "/menu", $"section#course-{id} h3"));
    }

    [Fact]
    public async Task The_menu_follows_the_order_the_admin_chose()
    {
        var admin = await site.OpenAsAdmin();

        Assert.Equal("/menu/courses", (await admin.Press("/menu/courses", "↑Move Drinks up")).Location);
        Assert.Equal(["Starters", "Main dishes", "Drinks", "Desserts"], await Names(site.Open(), "/menu", "[data-menu] h2"));

        await admin.Press("/menu/courses", "↓Move Starters down");
        Assert.Equal(["Main dishes", "Starters", "Drinks", "Desserts"], await Names(site.Open(), "/menu", "[data-menu] h2"));

        // The first can't go up and the last can't go down.
        var page = await admin.Get("/menu/courses");
        Assert.Equal(["↑Move Main dishes up", "↓Move Desserts down"], page.Html.QuerySelectorAll(".course-row button[disabled]").Select(b => b.TextContent));
        await admin.Send("/menu/courses", "/menu/courses/2/move", ("up", "true"));
        await admin.Send("/menu/courses", "/menu/courses/3/move", ("up", "false"));
        Assert.Equal(["Main dishes", "Starters", "Drinks", "Desserts"], await Names(admin, "/menu/courses", ".course-row h2"));
        Assert.Equal(404, (await admin.Send("/menu/courses", "/menu/courses/999/move", ("up", "true"))).Code);
    }

    [Fact]
    public async Task A_course_can_be_renamed_and_keeps_its_dishes()
    {
        var admin = await site.OpenAsAdmin();
        await Add(admin, "Grills", "المشويات");
        var id = await IdOf("Grills");
        await admin.Send("/menu/add", Dish("Kebab", id));

        var form = await admin.Get($"/menu/courses/{id}/edit");
        Assert.Equal(("Grills", "المشويات"), (Value(form, "NameEn"), Value(form, "NameAr")));

        // Saving without a change is fine.
        Assert.Equal("/menu/courses", (await admin.Send($"/menu/courses/{id}/edit", ("NameEn", "Grills"), ("NameAr", "المشويات"))).Location);
        Assert.Equal("/menu/courses", (await admin.Send($"/menu/courses/{id}/edit", ("NameEn", "From the fire"), ("NameAr", ""))).Location);
        Assert.Equal(["Kebab"], await Names(site.Open(), "/menu", $"section#course-{id} h3"));
        Assert.Equal("From the fire", (await Names(site.Open("ar"), "/menu", "[data-menu] h2")).Last());

        Assert.Equal(["There is already a course with this name"], (await admin.Send($"/menu/courses/{id}/edit", ("NameEn", "drinks"))).Errors);
        Assert.Equal(404, (await admin.Get("/menu/courses/999/edit")).Code);
        Assert.Equal(404, (await admin.Send("/menu/courses", "/menu/courses/999/edit", ("NameEn", "Nothing"))).Code);
    }

    [Fact]
    public async Task Only_an_empty_course_can_be_deleted()
    {
        var admin = await site.OpenAsAdmin();
        await Add(admin, "Grills");
        var id = await IdOf("Grills");
        await admin.Send("/menu/add", Dish("Kebab", id));

        // There is no button, and sending the form anyway doesn't help.
        Assert.Empty((await admin.Get("/menu/courses")).Html.QuerySelectorAll("form[action$='/delete']"));
        Assert.Equal("/menu/courses", (await admin.Send("/menu/courses", $"/menu/courses/{id}/delete")).Location);
        Assert.Contains("This course still has dishes.", (await admin.Get("/menu/courses")).Text);
        Assert.Equal(1, await site.Db(db => db.Dishes.CountAsync(d => d.CourseId == id)));

        await site.RemoveDish("Kebab");
        Assert.Equal("/menu/courses", (await admin.Press("/menu/courses", "Delete Grills")).Location);
        Assert.Contains("Grills removed from the menu.", (await admin.Get("/menu/courses")).Text);
        Assert.False(await site.Db(db => db.Courses.AnyAsync(c => c.Id == id)));
        Assert.Equal(404, (await admin.Send("/menu/courses", $"/menu/courses/{id}/delete")).Code);
    }

    [Theory]
    [InlineData("", "", "Enter the course name in English")]
    [InlineData("   ", "مشويات", "Enter the course name in English")]
    [InlineData(" STARTERS ", "", "There is already a course with this name")]
    [InlineData("Appetizers", "المقبلات", "There is already a course with this name")]
    [InlineData("1234567890123456789012345678901234567890123456789012345678901", "", "Use at most 60 characters")]
    public async Task Bad_names_are_explained(string english, string arabic, string problem)
    {
        var page = await Add(await site.OpenAsAdmin(), english, arabic);

        Assert.Equal([problem], page.Errors);

        // The page still shows the courses, and what was typed.
        Assert.Equal(4, page.Html.QuerySelectorAll(".course-row").Length);
        Assert.Equal(arabic, Value(page, "NameAr") ?? "");
        Assert.Equal(4, await site.Db(db => db.Courses.CountAsync()));
    }

    [Fact]
    public async Task Course_names_cannot_run_as_code()
    {
        const string name = "<img src=x onerror=alert(1)>";
        var admin = await site.OpenAsAdmin();
        await Add(admin, name);
        await admin.Send("/menu/add", Dish("Kebab", await IdOf(name)));

        foreach (var path in new[] { "/menu", "/menu/courses", "/menu/add", "/dashboard/activity" })
        {
            var html = (await admin.Get(path)).Html;
            Assert.Contains(name, html.Body!.TextContent);
            Assert.Empty(html.QuerySelectorAll("img[src=x]"));
        }
    }

    [Fact]
    public async Task Course_changes_are_recorded()
    {
        var admin = await site.OpenAsAdmin();
        var last = await site.Db(db => db.Activities.MaxAsync(a => a.Id));
        await Add(admin, "Grills");
        var id = await IdOf("Grills");
        await Add(admin, "Grills");
        await admin.Send($"/menu/courses/{id}/edit", ("NameEn", "Fire"));
        await admin.Send("/menu/courses", $"/menu/courses/{id}/move", ("up", "true"));
        await admin.Send("/menu/courses", $"/menu/courses/{id}/delete");

        var entries = await site.Db(db => db.Activities.Where(a => a.Id > last).OrderBy(a => a.Id).ToListAsync());
        Assert.Equal(
            ["AddCourse ok Grills", "AddCourse course.name.taken Grills", "EditCourse ok Fire", "EditCourse ok Fire", "DeleteCourse ok Fire"],
            entries.Select(e => $"{Site.Describe(e)} {e.Subject}"));
        Assert.All(entries, e => Assert.Equal(Site.Admin, e.Email));

        var shown = (await admin.Get("/dashboard/activity?kind=menu")).Text;
        Assert.All(["Adding a course", "Editing a course", "Deleting a course"], text => Assert.Contains(text, shown));
    }

    private static Task<Page> Add(Browser browser, string english, string arabic = "") =>
        browser.Send("/menu/courses", ("NameEn", english), ("NameAr", arabic));

    private static (string, string)[] Dish(string name, int course) =>
        [("NameEn", name), ("IngredientsEn", "x"), ("Price", "45"), ("CourseId", course.ToString()), ("Photo", "/img/a.jpg")];

    private static string? Value(Page page, string field) => page.Html.QuerySelector($"input[name={field}]")!.GetAttribute("value");

    private static async Task<string[]> Names(Browser browser, string page, string selector) =>
        [.. (await browser.Get(page)).Html.QuerySelectorAll(selector).Select(e => e.TextContent)];

    private Task<int> IdOf(string name) => site.Db(db => db.Courses.Where(c => c.Name.English == name).Select(c => c.Id).SingleAsync());
}
