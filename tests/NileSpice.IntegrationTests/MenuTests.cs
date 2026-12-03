using Microsoft.EntityFrameworkCore;

namespace NileSpice.IntegrationTests;

[Collection("site")]
public class MenuTests(Site site)
{
    private static (string, string)[] Dish(string name, string nameAr = "", string price = "90", string course = "1", string photo = "/img/a.jpg") =>
        [("NameEn", name), ("NameAr", nameAr), ("IngredientsEn", "Beans"), ("IngredientsAr", ""), ("Price", price), ("CourseId", course), ("Photo", photo)];

    [Fact]
    public async Task An_admin_adds_edits_and_deletes_a_dish_in_both_languages()
    {
        var admin = await site.OpenAsAdmin();

        Assert.Equal("/menu", (await admin.Send("/menu/add", Dish("Bessara", "بصارة"))).Location);
        Assert.Contains("Bessara added to the menu.", (await admin.Get("/menu")).Text);
        Assert.Contains("بصارة", (await site.Open("ar").Get("/menu")).Text);
        // No Arabic ingredients were given, so Arabic visitors see the English.
        Assert.Contains("Beans", (await site.Open("ar").Get("/menu")).Text);

        var id = await site.Db(db => db.Dishes.Where(d => d.Name.English == "Bessara").Select(d => d.Id).SingleAsync());
        Assert.Equal("/menu", (await admin.Send($"/menu/{id}/edit", Dish("Green bessara", price: "95"))).Location);
        var menu = (await site.Open().Get("/menu")).Text;
        Assert.Contains("Green bessara", menu);
        Assert.Contains("95 LE", menu);

        Assert.Equal("/menu", (await admin.Press("/menu", "Delete Green bessara")).Location);
        Assert.DoesNotContain("Green bessara", (await site.Open().Get("/menu")).Text);
        Assert.Equal(404, (await admin.Get($"/menu/{id}/edit")).Code);
        Assert.Equal(404, (await admin.Send("/menu", $"/menu/{id}/delete")).Code);
    }

    [Fact]
    public async Task Bad_values_are_explained()
    {
        var admin = await site.OpenAsAdmin();

        Assert.Equal(["Enter a price from 0 to 100000"], (await admin.Send("/menu/add", Dish("Bad", price: "-1"))).Errors);
        Assert.Equal(["Choose a course"], (await admin.Send("/menu/add", Dish("Bad", course: ""))).Errors);
        Assert.Equal(["This isn't valid"], (await admin.Send("/menu/add", Dish("Bad", course: "Soup"))).Errors);
        Assert.Equal(["Choose a course"], (await admin.Send("/menu/add", Dish("Bad", course: "99"))).Errors);
        Assert.StartsWith("Enter a web address", Assert.Single((await admin.Send("/menu/add", Dish("Bad", photo: "javascript:x"))).Errors));
        Assert.Equal(["This isn't valid"], (await admin.Send("/menu/add", Dish("Bad", price: "cheap"))).Errors);
        Assert.False(await site.Db(db => db.Dishes.AnyAsync(d => d.Name.English == "Bad")));
    }

    [Theory]
    [InlineData("en", "Starters", "Main dishes", "Desserts", "Drinks", "Karkadeh")]
    [InlineData("ar", "المقبلات", "الأطباق الرئيسية", "الحلو", "المشروبات", "كركديه")]
    public async Task The_menu_is_split_into_courses(string language, string starters, string mains, string desserts, string drinks, string karkadeh)
    {
        var html = (await site.Open(language).Get("/menu")).Html;

        Assert.Equal([starters, mains, desserts, drinks], html.QuerySelectorAll("[data-menu] h2").Select(h => h.TextContent));
        Assert.Equal([starters, mains, desserts, drinks], html.QuerySelectorAll(".courses a").Select(a => a.TextContent));
        Assert.All(html.QuerySelectorAll(".courses a"), a => Assert.NotNull(html.QuerySelector($"section{a.GetAttribute("href")}")));
        Assert.Equal([karkadeh], html.QuerySelectorAll("section#course-4 h3").Select(h => h.TextContent));
        Assert.Equal(11, html.QuerySelectorAll("[data-menu] .menu-row").Length);
    }

    [Theory]
    [InlineData("en", "Close")]
    [InlineData("ar", "اقفل")]
    public async Task The_menu_has_one_closed_card_for_a_bigger_look_at_a_dish(string language, string close)
    {
        var menu = (await site.Open(language).Get("/menu")).Html;

        var card = Assert.Single(menu.QuerySelectorAll("[data-menu] dialog[data-dish-card]"));
        Assert.False(card.HasAttribute("open"));
        Assert.Empty(card.QuerySelector("[data-card-body]")!.Children);
        Assert.Equal(close, card.QuerySelector("button[data-card-close]")!.GetAttribute("aria-label"));
    }

    [Fact]
    public async Task A_dish_can_move_to_another_course()
    {
        var admin = await site.OpenAsAdmin();
        await admin.Send("/menu/add", Dish("Sahlab", course: "3"));
        var id = await site.Db(db => db.Dishes.Where(d => d.Name.English == "Sahlab").Select(d => d.Id).SingleAsync());
        Assert.Equal("course-3", await CourseOf());
        Assert.Equal("3", (await admin.Get($"/menu/{id}/edit")).Html.QuerySelector("#CourseId option[selected]")!.GetAttribute("value"));

        await admin.Send($"/menu/{id}/edit", Dish("Sahlab", course: "4"));
        Assert.Equal("course-4", await CourseOf());
        Assert.Equal(1, await site.RemoveDish("Sahlab"));

        async Task<string?> CourseOf() => (await site.Open().Get("/menu")).Html.QuerySelector($"#dish-{id}")!.Closest("section")!.Id;
    }

    [Fact]
    public async Task Dish_text_cannot_run_as_code()
    {
        var admin = await site.OpenAsAdmin();
        await admin.Send("/menu/add", Dish("<script>alert(1)</script>"));

        var page = await site.Open().Get("/menu");

        Assert.Contains("<script>alert(1)</script>", page.Html.QuerySelector("[data-menu]")!.TextContent);
        Assert.Empty(page.Html.QuerySelectorAll("[data-menu] script"));
        Assert.Equal(1, await site.RemoveDish("<script>alert(1)</script>"));
    }
}
