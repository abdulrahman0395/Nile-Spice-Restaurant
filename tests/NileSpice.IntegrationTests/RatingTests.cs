using AngleSharp.Dom;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NileSpice.Domain.Dishes;

namespace NileSpice.IntegrationTests;

[Collection("site")]
public class RatingTests(Site site) : IAsyncLifetime
{
    private const string Dish = "Rated dish";
    private int _id;

    public async Task InitializeAsync()
    {
        var admin = await site.OpenAsAdmin();
        // The "Rating" field is what the admin form used to send. Now it does nothing.
        await admin.Send("/menu/add", ("NameEn", Dish), ("NameAr", "طبق"), ("IngredientsEn", "x"), ("Price", "45"), ("CourseId", "2"), ("Photo", "/img/a.jpg"), ("Rating", "5"));
        _id = await site.Db(db => db.Dishes.Where(d => d.Name.English == Dish).Select(d => d.Id).SingleAsync());
    }

    public async Task DisposeAsync()
    {
        await site.Db(db => db.DishRatings.ExecuteDeleteAsync());
        await site.RemoveDish(Dish);
    }

    [Fact]
    public async Task Customers_rate_change_and_remove_with_the_buttons_on_the_menu()
    {
        var (first, _) = await NewCustomer();
        var (second, _) = await NewCustomer();
        Assert.Equal("No ratings yet", await Shown(first));
        Assert.Empty(Pressed(await Row(first)));

        Assert.Equal($"/menu#dish-{_id}", (await first.Press("/menu", $"Give {Dish} 5 stars")).Location);
        Assert.Contains("Your rating is saved.", (await first.Get("/menu")).Text);
        Assert.Equal("Rated 5.0 (1 rating)", await Shown(first));
        Assert.Equal(["5"], Pressed(await Row(first)));
        Assert.Empty(Pressed(await Row(second)));

        await second.Press("/menu", $"Give {Dish} 2 stars");
        Assert.Equal("Rated 3.5 (2 ratings)", await Shown(site.Open()));
        Assert.Equal(["5"], Pressed(await Row(first)));

        await second.Press("/menu", $"Give {Dish} 1 star");
        Assert.Equal("Rated 3.0 (2 ratings)", await Shown(site.Open()));
        Assert.Equal(["1"], Pressed(await Row(second)));
        Assert.Equal(1, (await Row(second)).QuerySelectorAll(".star[data-on=true]").Length);
        Assert.Equal(5, (await Row(first)).QuerySelectorAll(".star[data-on=true]").Length);

        Assert.Equal($"/menu#dish-{_id}", (await first.Press("/menu", $"Remove your rating of {Dish}")).Location);
        Assert.Equal("Rated 1.0 (1 rating)", await Shown(site.Open()));
        await second.Press("/menu", $"Remove your rating of {Dish}");
        Assert.Equal("No ratings yet", await Shown(site.Open()));
        Assert.Equal("لسه محدش قيّمه", await Shown(site.Open("ar")));
    }

    [Fact]
    public async Task Visitors_employees_and_admins_cannot_rate()
    {
        (Browser Who, string Sent)[] others =
        [
            (site.Open(), "/account/sign-in?returnUrl="), (await site.OpenAsEmployee(), "/account/denied"), (await site.OpenAsAdmin(), "/account/denied")
        ];

        foreach (var (who, sent) in others)
        {
            Assert.Empty((await who.Get("/menu")).Html.QuerySelectorAll("[data-rate-form]"));
            Assert.StartsWith(sent, (await who.Send("/", $"/menu/{_id}/rate", ("stars", "5"))).Location);
            Assert.StartsWith(sent, (await who.Send("/", $"/menu/{_id}/rate/remove")).Location);
        }

        Assert.Empty(await Saved());
        Assert.NotNull((await others[0].Who.Get("/menu")).Html.QuerySelector(".rate-hint a[href='/account/sign-in?returnUrl=%2Fmenu']"));
        Assert.Null((await others[2].Who.Get("/menu")).Html.QuerySelector(".rate-hint"));
    }

    [Fact]
    public async Task An_admin_has_no_rating_field_and_editing_keeps_what_customers_said()
    {
        var (customer, _) = await NewCustomer();
        await customer.Press("/menu", $"Give {Dish} 2 stars");

        var admin = await site.OpenAsAdmin();
        Assert.Null((await admin.Get("/menu/add")).Html.QuerySelector("[name=Rating]"));
        Assert.Null((await admin.Get($"/menu/{_id}/edit")).Html.QuerySelector("[name=Rating]"));
        await admin.Send($"/menu/{_id}/edit", ("NameEn", Dish), ("IngredientsEn", "y"), ("Price", "50"), ("CourseId", "2"), ("Photo", "/img/a.jpg"), ("Rating", "5"));

        Assert.Equal("Rated 2.0 (1 rating)", await Shown(admin));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("6")]
    [InlineData("lots")]
    public async Task Only_one_to_five_stars_are_saved(string stars)
    {
        var (customer, email) = await NewCustomer();

        Assert.Equal($"/menu#dish-{_id}", (await customer.Send("/menu", $"/menu/{_id}/rate", ("stars", stars))).Location);
        Assert.Contains("Choose from 1 to 5 stars.", (await customer.Get("/menu")).Text);
        Assert.Equal(400, (await customer.SendFromScript("/menu", $"/menu/{_id}/rate", ("stars", stars))).Code);
        Assert.Empty(await Saved());
        Assert.Contains("RateDish dish.rating.range", await site.History(email));
    }

    [Fact]
    public async Task The_script_gets_just_the_new_stars()
    {
        var (customer, _) = await NewCustomer();

        var answer = await customer.SendFromScript("/menu", $"/menu/{_id}/rate", ("stars", "4"));
        Assert.Equal((200, "4"), (answer.Code, answer.Html.QuerySelector("[data-rating]")!.GetAttribute("data-rating")));
        Assert.Equal(["4"], Pressed(answer.Html.Body!));
        Assert.Null(answer.Html.QuerySelector("header"));
        Assert.DoesNotContain("Your rating is saved.", (await customer.Get("/menu")).Text);

        // Not a page to follow: the script has to see that it failed.
        Assert.Equal(401, (await site.Open().SendFromScript("/menu", $"/menu/{_id}/rate", ("stars", "4"))).Code);
        Assert.Equal(403, (await (await site.OpenAsAdmin()).SendFromScript("/menu", $"/menu/{_id}/rate", ("stars", "4"))).Code);
    }

    [Fact]
    public async Task A_dish_or_account_that_is_gone_saves_nothing()
    {
        var (customer, email) = await NewCustomer();
        Assert.Equal(404, (await customer.Send("/menu", "/menu/999999/rate", ("stars", "5"))).Code);
        Assert.Equal(404, (await customer.Send("/menu", "/menu/999999/rate/remove")).Code);

        await site.Db(db => db.Users.Where(u => u.Email == email).ExecuteDeleteAsync());
        Assert.StartsWith("/account/sign-in", (await customer.Send("/menu", $"/menu/{_id}/rate", ("stars", "5"))).Location);
        Assert.Empty(await Saved());
    }

    [Fact]
    public async Task Pressing_stars_quickly_keeps_one_rating()
    {
        var (_, email) = await NewCustomer();
        var customerId = await site.Db(db => db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync());

        // Two saves only clash when they start at the same moment, so they are started together, many times.
        for (var round = 0; round < 15; round++)
        {
            await site.Db(db => db.DishRatings.ExecuteDeleteAsync());
            var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var saves = Enumerable.Range(0, 20).Select(i => Save(start.Task, i % 5 + 1)).ToList();
            start.SetResult();

            Assert.All(await Task.WhenAll(saves), Assert.True);
            Assert.Single(await Saved());
        }

        async Task<bool> Save(Task start, int stars)
        {
            await using var scope = site.Services.CreateAsyncScope();
            var ratings = scope.ServiceProvider.GetRequiredService<IDishRatingRepository>();
            await start;
            return await ratings.SaveAsync(DishRating.Create(_id, customerId, stars).Value, CancellationToken.None);
        }
    }

    [Fact]
    public async Task Ratings_go_away_with_the_dish_or_the_account()
    {
        var (customer, email) = await NewCustomer();
        await customer.Press("/menu", $"Give {Dish} 5 stars");
        await site.Db(db => db.Users.Where(u => u.Email == email).ExecuteDeleteAsync());
        Assert.Empty(await Saved());

        var (other, _) = await NewCustomer();
        await other.Press("/menu", $"Give {Dish} 5 stars");
        Assert.Equal("/menu", (await (await site.OpenAsAdmin()).Press("/menu", $"Delete {Dish}")).Location);
        Assert.Empty(await Saved());
    }

    [Fact]
    public async Task Ratings_are_in_the_activity_history()
    {
        var (customer, email) = await NewCustomer();
        await customer.Press("/menu", $"Give {Dish} 4 stars");
        await customer.Press("/menu", $"Remove your rating of {Dish}");

        var rows = (await (await site.OpenAsAdmin()).Get($"/dashboard/activity?what=ratings&q={email}")).Html.QuerySelectorAll(".log tbody tr").Select(r => r.TextContent).ToArray();
        Assert.Equal(2, rows.Length);
        Assert.Contains("Removing a rating", rows[0]);
        Assert.Contains("Rating a dish", rows[1]);
        Assert.Contains($"{Dish} 4/5", rows[1]);
    }

    [Fact]
    public async Task The_best_rated_dishes_are_on_the_home_page()
    {
        await site.Db(db => db.DishRatings.ExecuteDeleteAsync());
        var (customer, _) = await NewCustomer();
        var (other, _) = await NewCustomer();
        await customer.Press("/menu", "Give Om Ali 4 stars");
        Assert.Equal(("From our menu", "Om Ali"), await Home());

        await customer.Press("/menu", "Give Kofta 3 stars");
        await customer.Press("/menu", "Give Karkadeh 4 stars");
        await other.Press("/menu", "Give Karkadeh 4 stars");
        // Same average as Om Ali, but more people said so.
        Assert.Equal(("Our top-rated dishes", "Karkadeh, Om Ali, Kofta"), await Home(3));
        Assert.Contains("Top-rated dishes", (await (await site.OpenAsEmployee()).Get("/staff")).Text);

        async Task<(string, string)> Home(int count = 1)
        {
            var html = (await site.Open().Get("/")).Html;
            Assert.Equal(3, html.QuerySelectorAll(".top-dish").Length);
            return (html.QuerySelector("#top-title")!.TextContent, string.Join(", ", html.QuerySelectorAll(".top-dish h3").Take(count).Select(h => h.TextContent)));
        }
    }

    [Fact]
    public async Task Signing_in_again_leads_back_to_the_dish()
    {
        Assert.Equal($"/menu#dish-{_id}", (await site.Open().Get($"/menu/{_id}/rate")).Location);
        Assert.Equal($"/menu#dish-{_id}", (await site.Open().Get($"/menu/{_id}/rate/remove")).Location);
    }

    private async Task<(Browser Browser, string Email)> NewCustomer()
    {
        var email = $"{Guid.NewGuid():N}@example.test";
        var browser = site.Open();
        await browser.Register(email);
        return (browser, email);
    }

    private Task<List<DishRating>> Saved() => site.Db(db => db.DishRatings.Where(r => r.DishId == _id).ToListAsync());

    private async Task<IElement> Row(Browser browser) => (await browser.Get("/menu")).Html.QuerySelector($"#dish-{_id}")!;

    private async Task<string> Shown(Browser browser) =>
        string.Join(' ', (await Row(browser)).QuerySelector(".rating")!.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static string[] Pressed(IElement place) => [.. place.QuerySelectorAll(".star[aria-pressed=true]").Select(b => b.GetAttribute("value")!)];
}
