using AngleSharp.Dom;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NileSpice.Domain.Reviews;

namespace NileSpice.IntegrationTests;

/// <summary>The form to rate, what people said, and ratings of the restaurant itself. Stars on the menu are in RatingTests.</summary>
[Collection("site")]
public class ReviewTests(Site site) : IAsyncLifetime
{
    private const string Dish = "Reviewed dish";
    private int _id;

    private string Page => $"/menu/{_id}/reviews";

    public async Task InitializeAsync()
    {
        var admin = await site.OpenAsAdmin();
        await admin.Send("/menu/add", ("NameEn", Dish), ("NameAr", "طبق"), ("IngredientsEn", "x"), ("Price", "45"), ("CourseId", "2"), ("Photo", ""));
        _id = await site.Db(db => db.Dishes.Where(d => d.Name.English == Dish).Select(d => d.Id).SingleAsync());
    }

    public async Task DisposeAsync()
    {
        await site.Db(db => db.Ratings.ExecuteDeleteAsync());
        await site.RemoveDish(Dish);
    }

    [Fact]
    public async Task Stars_and_a_comment_are_one_form_that_can_be_edited()
    {
        var (customer, _) = await NewCustomer("Salma Adel");
        var form = (await customer.Get(Page)).Html.QuerySelector("#my-rating")!;
        Assert.Equal($"Rate {Dish}", form.QuerySelector("legend")!.TextContent);
        Assert.Equal(("", 5, 5), await Form(customer));
        Assert.Single(form.QuerySelectorAll("button"));

        Assert.Equal(Page, (await customer.Fill(Page, ("stars", "4"), ("comment", "  Just like home.\r\n\r\n\r\n\r\nMore garlic, please!  "))).Location);
        Assert.Contains("Your rating is saved.", (await customer.Get(Page)).Text);

        // Only the first name is public.
        var visitor = (await site.Open().Get(Page)).Html;
        Assert.Equal(["Salma 4 stars: Just like home.\n\nMore garlic, please!"], Reviews(visitor));
        Assert.DoesNotContain("Adel", visitor.Body!.TextContent);
        Assert.Empty(visitor.QuerySelectorAll("textarea, .review__tools"));

        // There is no second form, only the one to edit. It starts with what was said.
        var page = (await customer.Get(Page)).Html;
        Assert.Equal(["Salma (you) 4 stars: Just like home.\n\nMore garlic, please!"], Reviews(page));
        Assert.Single(page.QuerySelectorAll("[data-rate-form]"));
        Assert.Equal("details", page.QuerySelector("#my-rating")!.LocalName);
        Assert.Equal($"Edit your rating of {Dish}", Words(page.QuerySelector("#my-rating summary")!));
        Assert.Equal(("Just like home.\n\nMore garlic, please!", 5, 5), await Form(customer));
        Assert.Equal("4", page.QuerySelector("#my-rating [name=stars][checked]")!.GetAttribute("value"));

        // New stars alone keep the comment.
        await customer.Fill(Page, ("stars", "2"));
        Assert.Equal(["Salma 2 stars: Just like home.\n\nMore garlic, please!"], Reviews((await site.Open().Get(Page)).Html));
        await customer.Fill(Page, ("comment", "Better now."));
        Assert.Equal(["Salma 2 stars: Better now."], Reviews((await site.Open().Get(Page)).Html));
        await customer.Fill(Page, ("comment", " "));
        Assert.Equal(["Salma 2 stars"], Reviews((await site.Open().Get(Page)).Html));

        // The comment goes with the stars.
        await customer.Fill(Page, ("comment", "Again"));
        var remove = (await customer.Get(Page)).Html.QuerySelector("form[data-confirm]")!;
        Assert.Equal(($"Remove your rating of {Dish}?", "Remove"), (remove.GetAttribute("data-confirm"), remove.GetAttribute("data-confirm-button")));
        await customer.Press(Page, $"Remove your rating of {Dish}");
        Assert.Empty(Reviews((await site.Open().Get(Page)).Html));
        Assert.Contains("Nobody has said anything yet.", (await site.Open().Get(Page)).Text);
        Assert.Equal(("", 5, 5), await Form(customer));
    }

    [Fact]
    public async Task A_comment_needs_stars()
    {
        var (customer, _) = await NewCustomer("Salma Adel");
        Assert.Equal(Page, (await customer.Fill(Page, ("comment", "No stars."))).Location);
        Assert.Contains("Choose from 1 to 5 stars.", (await customer.Get(Page)).Text);
        Assert.False(await site.Db(db => db.Ratings.AnyAsync()));
    }

    [Fact]
    public async Task Your_own_is_first_so_you_can_edit_it()
    {
        var (customer, _) = await NewCustomer("Salma Adel");
        await customer.Fill(Page, ("stars", "1"), ("comment", "Mine"));
        var (other, _) = await NewCustomer("Omar Zaki");
        await other.Fill(Page, ("stars", "5"), ("comment", "Newer"));

        Assert.Equal(["Salma (you) 1 star: Mine", "Omar 5 stars: Newer"], Reviews((await customer.Get(Page)).Html));
        Assert.Equal(["Omar 5 stars: Newer", "Salma 1 star: Mine"], Reviews((await site.Open().Get(Page)).Html));
        var tools = (await customer.Get(Page)).Html.QuerySelectorAll(".review__tools");
        Assert.Equal("Mine", tools.Single().Closest(".review")!.QuerySelector(".review__words")!.TextContent);

        // For a visitor, the newest are first, also when the older ones are from accounts that are gone.
        await Fill(2, _id);
        Assert.Equal(["Omar 5 stars: Newer", "Salma 1 star: Mine"], Reviews((await site.Open().Get(Page)).Html).Take(2));
    }

    [Fact]
    public async Task A_customer_rates_the_restaurant()
    {
        var (customer, _) = await NewCustomer("Salma Adel");
        var (other, _) = await NewCustomer("Omar Zaki");
        await customer.Fill(Page, ("stars", "1"));
        Assert.Contains("No ratings yet", (await site.Open().Get("/reviews")).Text);
        Assert.Equal("Rate Nile & Spice", (await customer.Get("/reviews")).Html.QuerySelector("#my-rating legend")!.TextContent);

        Assert.Equal("/reviews", (await customer.Fill("/reviews", ("stars", "5"))).Location);
        Assert.Contains("Your rating is saved.", (await customer.Get("/reviews")).Text);
        Assert.Equal("/reviews", (await customer.Fill("/reviews", ("stars", "4"), ("comment", "Kind people."))).Location);
        await other.Fill("/reviews", ("stars", "1"));

        var page = (await site.Open().Get("/reviews")).Html;
        Assert.Equal("Rated 2.5 (2 ratings)", Words(page.QuerySelector(".rating")!));
        Assert.Equal(["Omar 1 star", "Salma 4 stars: Kind people."], Reviews(page));

        // A dish and the restaurant don't mix.
        Assert.Equal(["Salma 1 star"], Reviews((await site.Open().Get(Page)).Html));

        Assert.Equal("/reviews", (await customer.Press("/reviews", "Remove your rating of Nile & Spice")).Location);
        Assert.Equal(["Omar 1 star"], Reviews((await site.Open().Get("/reviews")).Html));
        Assert.Equal(["Salma 1 star"], Reviews((await site.Open().Get(Page)).Html));
    }

    [Fact]
    public async Task The_home_page_shows_the_newest_comments_whatever_they_say()
    {
        Assert.Contains("No ratings yet", (await site.Open().Get("/")).Html.QuerySelector("#guests")!.TextContent);

        foreach (var (stars, comment) in new[] { (5, "First"), (4, "Second"), (1, "Awful"), (5, "Fourth") })
        {
            var (customer, _) = await NewCustomer("Salma Adel");
            await customer.Fill("/reviews", ("stars", $"{stars}"), ("comment", comment));
        }

        var (quiet, _) = await NewCustomer("Omar Zaki");
        await quiet.Send("/reviews", "/reviews/rate", ("stars", "5"));

        var guests = (await site.Open().Get("/")).Html.QuerySelector("#guests")!;
        Assert.Equal("Rated 4.0 (5 ratings)", Words(guests.QuerySelector(".rating")!));
        Assert.Equal(["Salma 5 stars: Fourth", "Salma 1 star: Awful", "Salma 4 stars: Second"], Reviews(guests));
        Assert.Equal("/reviews", guests.QuerySelector("a.link")!.GetAttribute("href"));
        Assert.Empty((await quiet.Get("/")).Html.QuerySelectorAll(".review__tools, textarea"));
    }

    [Theory]
    [InlineData("visitor", "/account/sign-in?returnUrl=")]
    [InlineData("employee", "/account/denied")]
    [InlineData("admin", "/account/denied")]
    public async Task Only_customers_can_say_something_and_nobody_can_change_what_they_said(string who, string sent)
    {
        var (customer, _) = await NewCustomer("Salma Adel");
        await customer.Fill("/reviews", ("stars", "2"), ("comment", "Too salty."));
        await customer.Fill(Page, ("stars", "1"), ("comment", "Cold."));

        var browser = who switch { "admin" => await site.OpenAsAdmin(), "employee" => await site.OpenAsEmployee(), _ => site.Open() };
        foreach (var page in new[] { "/reviews", $"/menu/{_id}" })
        {
            foreach (var action in new[] { "rate", "rate/remove" })
            {
                Assert.StartsWith(sent, (await browser.Send("/", $"{page}/{action}", ("stars", "5"), ("comment", "Great!"))).Location);
            }
        }

        foreach (var (page, said) in new[] { ("/reviews", "Salma 2 stars: Too salty."), (Page, "Salma 1 star: Cold.") })
        {
            var html = (await browser.Get(page)).Html;
            Assert.Equal([said], Reviews(html));
            Assert.Empty(html.QuerySelectorAll("main form"));
        }

        // Editing the dish leaves it alone too.
        var admin = await site.OpenAsAdmin();
        await admin.Send($"/menu/{_id}/edit", ("NameEn", Dish), ("IngredientsEn", "y"), ("Price", "50"), ("CourseId", "1"), ("Photo", ""));
        Assert.Equal(["Salma 1 star: Cold."], Reviews((await site.Open().Get(Page)).Html));
    }

    [Fact]
    public async Task A_customer_cannot_touch_what_another_one_said()
    {
        var (customer, _) = await NewCustomer("Salma Adel");
        var (other, _) = await NewCustomer("Omar Zaki");
        await customer.Fill(Page, ("stars", "1"), ("comment", "Cold."));

        await other.Send("/menu", $"/menu/{_id}/rate/remove");
        Assert.Equal(["Salma 1 star: Cold."], Reviews((await other.Get(Page)).Html));
        Assert.Empty((await other.Get(Page)).Html.QuerySelectorAll(".review__tools"));
        await other.Send("/menu", $"/menu/{_id}/rate", ("stars", "5"), ("comment", "Hot!"));
        Assert.Equal(["Omar 5 stars: Hot!", "Salma 1 star: Cold."], Reviews((await site.Open().Get(Page)).Html));
    }

    [Fact]
    public async Task What_people_said_stays_when_their_account_is_deleted()
    {
        var admin = await site.OpenAsAdmin();
        foreach (var name in new[] { "Salma Adel", "Omar Zaki" })
        {
            var (customer, email) = await NewCustomer(name);
            foreach (var page in new[] { "/reviews", $"/menu/{_id}" })
            {
                await customer.Send("/", $"{page}/rate", ("stars", "1"), ("comment", $"Never again, says {name[..5].Trim()}."));
            }

            var id = await site.Db(db => db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync());
            Assert.Equal("/dashboard/users", (await admin.Press($"/dashboard/users/{id}", "Delete the account")).Location);
        }

        string[] left = ["A former customer 1 star: Never again, says Omar.", "A former customer 1 star: Never again, says Salma."];
        foreach (var reader in new[] { site.Open(), admin, (await NewCustomer("Hana Tarek")).Browser })
        {
            Assert.Equal(left, Reviews((await reader.Get("/reviews")).Html));
            Assert.Equal(left, Reviews((await reader.Get(Page)).Html));
            Assert.Equal("Rated 1.0 (2 ratings)", Words((await Row(reader)).QuerySelector(".rating")!));

            // Nobody else is taken for the person who left.
            Assert.Empty((await Row(reader)).QuerySelectorAll(".rate .stars-shown"));
            Assert.Empty((await reader.Get("/reviews")).Html.QuerySelectorAll(".review__you, .review__tools"));
        }

        Assert.Equal("زبون قديم", (await site.Open("ar").Get("/reviews")).Html.QuerySelector(".review bdi")!.TextContent);
    }

    [Fact]
    public async Task What_people_said_goes_with_the_dish()
    {
        var (customer, _) = await NewCustomer("Salma Adel");
        await customer.Send("/menu", $"/menu/{_id}/rate", ("stars", "1"));
        await customer.Send("/reviews", "/reviews/rate", ("stars", "3"));

        var admin = await site.OpenAsAdmin();
        var form = (await Row(admin)).QuerySelector("form[data-confirm]")!;
        Assert.Equal("It will disappear from the menu, and its ratings with it. You can't undo this.", form.GetAttribute("data-confirm-text"));
        Assert.Equal("/menu", (await admin.Press("/menu", $"Delete {Dish}")).Location);

        Assert.Equal([null], await site.Db(db => db.Ratings.Select(r => r.DishId).ToListAsync()));
        Assert.Equal(404, (await customer.Get(Page)).Code);
        Assert.Equal(404, (await customer.Send("/menu", $"/menu/{_id}/rate", ("stars", "5"), ("comment", "Where is it?"))).Code);
    }

    [Fact]
    public async Task Comments_cannot_run_as_code_and_have_a_limit()
    {
        var (customer, email) = await NewCustomer("Salma<b> Adel");
        const string code = "<img src=x onerror=alert(1)> \"'</textarea><script>alert(1)</script>";
        await customer.Fill("/reviews", ("stars", "3"), ("comment", code));

        foreach (var page in new[] { "/reviews", "/" })
        {
            var html = (await customer.Get(page)).Html;
            Assert.Equal([$"Salma<b> (you) 3 stars: {code}"], Reviews(html));
            Assert.Empty(html.QuerySelectorAll("main script, img[src=x]"));
        }

        Assert.Equal(code, (await Form(customer, "/reviews")).Comment);
        await customer.Fill("/reviews", ("comment", new string('x', Rating.MaxCommentLength + 1)));
        Assert.Contains("Use at most 500 characters", (await customer.Get("/reviews")).Text);
        Assert.Contains("RateRestaurant rating.comment.too-long", await site.History(email));
        Assert.Equal([$"Salma<b> 3 stars: {code}"], Reviews((await site.Open().Get("/reviews")).Html));
        await customer.Fill("/reviews", ("comment", new string('x', Rating.MaxCommentLength)));
        Assert.Equal([$"Salma<b> 3 stars: {new string('x', Rating.MaxCommentLength)}"], Reviews((await site.Open().Get("/reviews")).Html));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("6")]
    [InlineData("lots")]
    public async Task The_restaurant_gets_one_to_five_stars_too(string stars)
    {
        var (customer, _) = await NewCustomer("Salma Adel");
        Assert.Equal("/reviews", (await customer.Send("/reviews", "/reviews/rate", ("stars", stars))).Location);
        Assert.Contains("Choose from 1 to 5 stars.", (await customer.Get("/reviews")).Text);
        Assert.False(await site.Db(db => db.Ratings.AnyAsync()));
    }

    [Fact]
    public async Task The_card_on_the_menu_gets_just_the_newest_reviews()
    {
        var (customer, _) = await NewCustomer("Salma Adel");
        await Fill(5, _id);
        var answer = await customer.SendFromScript("/menu", $"/menu/{_id}/rate", ("stars", "4"), ("comment", "Warm."));
        Assert.Equal((200, "4 stars"), (answer.Code, answer.Html.QuerySelector(".rate .stars-shown")!.GetAttribute("aria-label")));

        // The script shows what is wrong next to the form, so nothing that was typed is lost.
        answer = await customer.SendFromScript("/menu", $"/menu/{_id}/rate", ("stars", "4"), ("comment", new string('x', 501)));
        Assert.Equal((400, "Use at most 500 characters"), (answer.Code, answer.Text.Trim()));

        var card = (await customer.GetFromScript(Page)).Html;
        Assert.Equal(4, Reviews(card).Length);
        Assert.Equal("Salma (you) 4 stars: Warm.", Reviews(card)[0]);
        Assert.Null(card.QuerySelector("header"));
        Assert.Equal(("See all 6 ratings", Page), (card.QuerySelector("p a.link")!.TextContent, card.QuerySelector("p a.link")!.GetAttribute("href")));
        Assert.Equal(6, Reviews((await customer.Get(Page)).Html).Length);

        Assert.Equal($"/menu#dish-{_id}", card.QuerySelector("[data-rate-form] [name=returnUrl]")!.GetAttribute("value"));
        Assert.Equal(401, (await site.Open().SendFromScript("/menu", $"/menu/{_id}/rate", ("stars", "4"), ("comment", "x"))).Code);
        Assert.Equal(404, (await customer.GetFromScript("/menu/999999/reviews")).Code);
        Assert.Equal(404, (await customer.Get("/menu/999999/reviews")).Code);
        var signIn = (await site.Open().GetFromScript(Page)).Html.QuerySelector("a.link")!;
        Assert.Equal($"/account/sign-in?returnUrl={Uri.EscapeDataString(Page)}", signIn.GetAttribute("href"));
    }

    [Fact]
    public async Task A_long_list_has_pages_and_leaves_nobody_out()
    {
        await Fill(23, _id);
        await Fill(21, null);

        foreach (var (path, total) in new[] { (Page, 23), ("/reviews", 21) })
        {
            var first = (await site.Open().Get(path)).Html;
            Assert.Equal(20, Reviews(first).Length);
            Assert.Equal($"{path}?page=2", first.QuerySelector(".pager a[rel=next]")!.GetAttribute("href"));
            var second = (await site.Open().Get($"{path}?page=2")).Html;
            Assert.Equal(total - 20, Reviews(second).Length);
            Assert.Equal(total, Reviews(first).Concat(Reviews(second)).Distinct().Count());
            Assert.Equal(total - 20, Reviews((await site.Open().Get($"{path}?page=99")).Html).Length);
            Assert.Equal(20, Reviews((await site.Open().Get($"{path}?page=-4")).Html).Length);
        }
    }

    [Fact]
    public async Task Pressing_save_for_the_restaurant_quickly_keeps_one_rating()
    {
        var (_, email) = await NewCustomer("Salma Adel");
        var customerId = await site.Db(db => db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync());

        for (var round = 0; round < 15; round++)
        {
            await site.Db(db => db.Ratings.ExecuteDeleteAsync());
            var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var saves = Enumerable.Range(0, 20).Select(i => Save(start.Task, i % 5 + 1)).ToList();
            start.SetResult();

            Assert.All(await Task.WhenAll(saves), Assert.True);
            Assert.Equal(1, await site.Db(db => db.Ratings.CountAsync()));
        }

        async Task<bool> Save(Task start, int stars)
        {
            await using var scope = site.Services.CreateAsyncScope();
            var ratings = scope.ServiceProvider.GetRequiredService<IRatingRepository>();
            await start;
            return await ratings.SaveAsync(Rating.Create(null, customerId, stars, "x", DateTimeOffset.UtcNow).Value, CancellationToken.None);
        }
    }

    [Fact]
    public async Task Reviews_are_in_the_activity_history()
    {
        var (customer, email) = await NewCustomer("Salma Adel");
        await customer.Fill("/reviews", ("stars", "4"), ("comment", "Secret words"));
        await customer.Send("/reviews", "/reviews/rate/remove");
        await customer.Fill(Page, ("stars", "3"), ("comment", "Secret words"));

        var rows = (await (await site.OpenAsAdmin()).Get($"/dashboard/activity?what=ratings&q={email}")).Html.QuerySelectorAll(".log tbody tr").Select(r => r.TextContent).ToArray();
        string[] expected = ["Rating a dish", "Removing a rating of the restaurant", "Rating the restaurant"];
        Assert.Equal(expected.Length, rows.Length);
        Assert.All(expected.Zip(rows), pair => Assert.Contains(pair.First, pair.Second));
        Assert.Contains($"{Dish} 3/5", rows[0]);
        Assert.Contains("4/5", rows[2]);
        Assert.All(rows, row => Assert.DoesNotContain("Secret", row));
    }

    [Fact]
    public async Task Signing_in_again_leads_back()
    {
        Assert.Equal($"/menu#dish-{_id}", (await site.Open().Get($"/menu/{_id}/rate")).Location);
        Assert.Equal("/reviews", (await site.Open().Get("/reviews/rate")).Location);
        Assert.Equal("/reviews", (await site.Open().Get("/reviews/rate/remove")).Location);

        // A made-up address from another site isn't followed.
        var (customer, _) = await NewCustomer("Salma Adel");
        Assert.Equal($"/menu#dish-{_id}", (await customer.Send("/menu", $"/menu/{_id}/rate", ("stars", "3"), ("returnUrl", "https://evil.example"))).Location);
    }

    /// <summary>What is in the form, how many stars it offers, and how many of them it insists on.</summary>
    private async Task<(string Comment, int Stars, int Required)> Form(Browser browser, string? page = null)
    {
        var form = (await browser.Get(page ?? Page)).Html.QuerySelectorAll("[data-rate-form]").Single();
        return (form.QuerySelector("textarea[name=comment]")!.TextContent, form.QuerySelectorAll("[type=radio][name=stars]").Length, form.QuerySelectorAll("[required]").Length);
    }

    private async Task<(Browser Browser, string Email)> NewCustomer(string name)
    {
        var email = $"{Guid.NewGuid():N}@example.test";
        var browser = site.Open();
        await browser.Send("/account/register", ("FullName", name), ("Email", email), ("BirthDate", "1999-05-30"),
            ("Password", "correct horse"), ("ConfirmPassword", "correct horse"));
        return (browser, email);
    }

    /// <summary>Ratings from accounts that were deleted, each with a comment of its own.</summary>
    private Task<int> Fill(int count, int? dishId) => site.Db(async db =>
    {
        for (var i = 0; i < count; i++)
        {
            await db.Database.ExecuteSqlAsync($"INSERT INTO Ratings (DishId, Stars, Comment) VALUES (CAST({dishId} AS int), 3, {$"Number {i}"})");
        }

        return count;
    });

    private async Task<IElement> Row(Browser browser) => (await browser.Get("/menu")).Html.QuerySelector($"#dish-{_id}")!;

    private static string[] Reviews(IParentNode place) => [.. place.QuerySelectorAll(".review").Select(review =>
    {
        var who = Words(review.QuerySelector("b")!);
        var stars = review.QuerySelector(".stars-shown")!.GetAttribute("aria-label");
        var words = review.QuerySelector(".review__words")?.TextContent;
        return words is null ? $"{who} {stars}" : $"{who} {stars}: {words}";
    })];

    private static string Words(IElement element) => string.Join(' ', element.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
