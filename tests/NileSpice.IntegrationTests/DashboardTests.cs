using Microsoft.EntityFrameworkCore;
using NileSpice.Domain.Activities;

namespace NileSpice.IntegrationTests;

[Collection("site")]
public class DashboardTests(Site site)
{
    private static string NewEmail() => $"{Guid.NewGuid():N}@example.test";

    private static string[] Emails(Page page) =>
        [.. page.Html.QuerySelectorAll(".log tbody tr").Select(r => r.QuerySelector("small bdi")?.TextContent.Trim() ?? "")];

    [Fact]
    public async Task The_user_list_can_be_searched_and_filtered()
    {
        var (first, second) = (NewEmail(), NewEmail());
        await site.Open().Register(first);
        await site.Open().Register(second);
        for (var i = 0; i < 5; i++) await site.Open().SignIn(second, "wrong-password");
        var admin = await site.OpenAsOwner();

        Assert.Equal([first], Emails(await admin.Get($"/dashboard/users?q={first}")));
        Assert.Equal([first], Emails(await admin.Get($"/dashboard/users?q={first}&method=Password&role=Customer&status=new")));
        Assert.Empty(Emails(await admin.Get($"/dashboard/users?q={first}&method=Google")));
        Assert.Empty(Emails(await admin.Get($"/dashboard/users?q={first}&role=Owner")));
        Assert.Empty(Emails(await admin.Get($"/dashboard/users?q={first}&status=locked")));
        Assert.Equal([second], Emails(await admin.Get($"/dashboard/users?q={second}&status=locked")));
        Assert.Equal([Site.Owner], Emails(await admin.Get("/dashboard/users?role=Owner")));
        Assert.Equal([Site.Chef], Emails(await admin.Get("/dashboard/users?role=Chef")));

        // The newest account comes first when asked, and the choice stays while paging.
        Assert.Equal([second, first], Emails(await admin.Get("/dashboard/users?sort=newest"))[..2]);
        Assert.Equal("newest", (await admin.Get("/dashboard/users?sort=newest")).Html.QuerySelector("#sort option[selected]")!.GetAttribute("value"));

        // The last person to sign in comes first.
        Assert.Equal(Site.Owner, Emails(await admin.Get("/dashboard/users"))[0]);
        Assert.Contains("Nothing matches", (await admin.Get("/dashboard/users?q=nobody-like-this")).Text);
        Assert.Contains("Nothing matches", (await admin.Get("/dashboard/users?q=%25")).Text);
    }

    [Fact]
    public async Task The_activity_list_can_be_filtered()
    {
        var email = NewEmail();
        await site.Open().Register(email);
        await site.Open().SignIn(email, "wrong-password");
        var admin = await site.OpenAsOwner();

        Assert.Equal(["Sign-in", "New account"], await Titles(""));
        Assert.Equal(["Sign-in"], await Titles("&what=sign-ins"));
        Assert.Equal(["New account"], await Titles("&what=accounts&result=worked&days=1"));
        Assert.Equal(["Sign-in"], await Titles("&result=failed&days=30"));
        Assert.Empty(await Titles("&what=menu"));
        Assert.Equal(2, (await Titles("&what=made-up&result=made-up&days=made-up")).Length);

        async Task<string[]> Titles(string filters) => [.. (await admin.Get($"/dashboard/activity?q={email}{filters}")).Html
            .QuerySelectorAll(".log tbody tr td:nth-child(3) div").Select(d => d.FirstChild!.TextContent.Trim())];
    }

    [Fact]
    public async Task Yesterday_is_not_today()
    {
        var email = NewEmail();
        await Add(email, DateTimeOffset.UtcNow.AddDays(-1));
        await Add(email, DateTimeOffset.UtcNow.AddDays(-7));
        await Add(email, DateTimeOffset.UtcNow);
        var admin = await site.OpenAsOwner();

        Assert.Single(Emails(await admin.Get($"/dashboard/activity?q={email}&days=1")));
        Assert.Equal(2, Emails(await admin.Get($"/dashboard/activity?q={email}&days=7")).Length);
        Assert.Equal(3, Emails(await admin.Get($"/dashboard/activity?q={email}&days=30")).Length);
    }

    [Fact]
    public async Task Long_lists_have_pages_that_keep_the_filter()
    {
        var email = NewEmail();
        for (var i = 0; i < 30; i++) await Add(email, DateTimeOffset.UtcNow);
        var admin = await site.OpenAsOwner();

        var first = await admin.Get($"/dashboard/activity?q={email}&result=worked");
        Assert.Equal(25, Emails(first).Length);
        Assert.Contains("30 entries", first.Text);
        Assert.Contains("Page 1 of 2", first.Text);
        Assert.Null(first.Html.QuerySelector("a[rel=prev]"));

        var second = await admin.Get(first.Html.QuerySelector("a[rel=next]")!.GetAttribute("href")!);
        Assert.Equal(5, Emails(second).Length);
        Assert.Null(second.Html.QuerySelector("a[rel=next]"));
        Assert.Equal(25, Emails(await admin.Get(second.Html.QuerySelector("a[rel=prev]")!.GetAttribute("href")!)).Length);

        foreach (var page in new[] { "2147483647", "99", "-5", "abc", "" })
        {
            Assert.Equal(200, (await admin.Get($"/dashboard/activity?q={email}&page={page}")).Code);
            Assert.Equal(200, (await admin.Get($"/dashboard/users?page={page}")).Code);
        }
    }

    [Fact]
    public async Task A_person_has_a_page_with_their_history()
    {
        var email = NewEmail();
        await site.Open().Register(email);
        var admin = await site.OpenAsOwner();

        var list = await admin.Get($"/dashboard/users?q={email}");
        var person = await admin.Get(list.Html.QuerySelector(".log tbody a")!.GetAttribute("href")!);

        Assert.Equal("Test Person", person.Heading);
        Assert.Equal(["Customer", "Password"], person.Html.QuerySelectorAll(".facts dd").Take(2).Select(d => d.TextContent.Trim()));
        Assert.Equal([email], Emails(person));
        Assert.Equal(404, (await admin.Get($"/dashboard/users/{Guid.NewGuid()}")).Code);
    }

    [Fact]
    public async Task Text_from_outside_cannot_run_as_code()
    {
        var admin = await site.OpenAsOwner();
        await admin.Send("/menu/add", ("NameEn", "<img src=x onerror=alert(1)>"), ("IngredientsEn", "x"), ("Price", "1"), ("CourseId", "2"), ("Photo", "/a.jpg"));

        var page = await admin.Get("/dashboard/activity?what=menu&q=onerror");

        Assert.Contains("<img src=x onerror=alert(1)>", page.Text);
        Assert.Null(page.Html.QuerySelector("main img"));
        Assert.Equal(1, await site.RemoveDish("<img src=x onerror=alert(1)>"));
    }

    [Fact]
    public async Task The_newest_people_come_first_and_link_to_their_page()
    {
        var admin = await site.OpenAsOwner();
        var people = Enumerable.Range(0, 6).Select(_ => NewEmail()).ToList();
        foreach (var email in people) await site.Open().Register(email);

        // This one fails, because the email is taken, so it is not in the list.
        await site.Open().Register(people[0]);

        var rows = await Rows();
        Assert.Equal(people.AsEnumerable().Reverse().Take(5), rows.Select(r => r.QuerySelector("small")!.TextContent.Trim()));
        Assert.Equal("With a password", rows[0].QuerySelectorAll("td")[1].TextContent);
        var link = rows[0].QuerySelector("a")!.GetAttribute("href")!;
        Assert.Contains(people[5], (await admin.Get(link)).Text);

        // A deleted person still registered, but has no page.
        await admin.Press(link, "Delete the account");
        rows = await Rows();
        Assert.Contains("Deleted account", rows[0].TextContent);
        Assert.Null(rows[0].QuerySelector("a"));

        async Task<AngleSharp.Dom.IElement[]> Rows() => [.. (await admin.Get("/dashboard")).Html.QuerySelectorAll(".log--people tbody tr")];
    }

    [Fact]
    public async Task Only_admins_see_links_to_the_dashboard()
    {
        Assert.NotNull((await (await site.OpenAsOwner()).Get("/staff")).Html.QuerySelector("nav a[href='/dashboard']"));
        Assert.NotNull((await (await site.OpenAsOwner()).Get("/staff")).Html.QuerySelector("main a[href='/dashboard']"));
        Assert.Null((await (await site.OpenAsWaiter()).Get("/staff")).Html.QuerySelector("a[href='/dashboard']"));
        Assert.Null((await site.Open().Get("/")).Html.QuerySelector("a[href='/dashboard']"));
    }

    private Task Add(string email, DateTimeOffset at) => site.Db(db =>
    {
        db.Activities.Add(ActivityEntry.Create(at, ActivityKind.SignIn, null, null, email, "Password", null, "::1", null));
        return db.SaveChangesAsync();
    });
}

public sealed class FreshSite : Site;

public class DashboardTotalsTests(FreshSite site) : IClassFixture<FreshSite>
{
    [Fact]
    public async Task The_overview_counts_right()
    {
        // Nobody has signed in yet except the admin looking at the page.
        var admin = await site.OpenAsOwner();
        Assert.Equal(["6", "0", "0", "0", "1", "0", "0"], await Totals());

        await site.OpenAsWaiter();
        await site.OpenAsCustomer();
        for (var i = 0; i < 5; i++) await site.Open().SignIn(Site.Waiter, "wrong-password");
        await site.Open().Register("new@example.test");
        await site.Db(db =>
        {
            foreach (var (days, method, reason) in new (int, string, string?)[]
                     { (0, "Google", null), (1, "Google", null), (1, "Google", null), (13, "Password", null), (14, "Password", null), (1, "Google", "account.locked") })
            {
                db.Activities.Add(ActivityEntry.Create(DateTimeOffset.UtcNow.AddDays(-days), ActivityKind.SignIn, reason, null, "x@example.test", method, null, null, null));
            }

            return db.SaveChangesAsync();
        });

        // 7 people, 1 registered today, 4 sign-ins today (3 with a password and 1 with Google), 5 failed, 1 locked.
        Assert.Equal(["7", "0", "1", "1", "4", "5", "1"], await Totals());

        var days = (await admin.Get("/dashboard")).Html.QuerySelectorAll("[aria-labelledby=chart-title] .chart__day").Select(d => d.GetAttribute("aria-label")!).ToList();
        Assert.Equal(14, days.Count);
        Assert.EndsWith("3 with a password, 1 with Google, 5 failed", days[13]);
        Assert.EndsWith("0 with a password, 2 with Google, 1 failed", days[12]);
        Assert.EndsWith("1 with a password, 0 with Google, 0 failed", days[0]);
        Assert.All(days[1..12], d => Assert.EndsWith("0 with a password, 0 with Google, 0 failed", d));

        // Each number links to the list behind it.
        var links = (await admin.Get("/dashboard")).Html.QuerySelectorAll(".totals a").Select(a => a.GetAttribute("href")!).ToList();
        var counts = new List<string>();
        foreach (var link in links) counts.Add((await admin.Get(link)).Html.QuerySelector(".list-count")!.TextContent);
        Assert.Equal(["7 people", "0 people", "1 entry", "1 entry", "4 entries", "5 entries", "1 person"], counts);

        async Task<string[]> Totals() => [.. (await admin.Get("/dashboard")).Html.QuerySelectorAll(".totals strong").Select(s => s.TextContent)];
    }
}

/// <summary>The people who made their own account.</summary>
public class RegistrationTests(FreshSite site) : IClassFixture<FreshSite>
{
    [Fact]
    public async Task The_overview_shows_who_registered()
    {
        var admin = await site.OpenAsOwner();
        var empty = await admin.Get("/dashboard");
        Assert.Contains("Nobody has registered yet.", empty.Text);
        Assert.Contains("Nobody registered during these 14 days.", empty.Text);

        await site.Open().Register("first@example.test");
        await site.Open().Register("second@example.test");

        // Neither of these is a new registration.
        await site.Open().Register("second@example.test");
        await admin.Fill("/dashboard/users/add", ("FullName", "Added By Admin"), ("Email", "added@example.test"), ("BirthDate", "1995-02-03"),
            ("Password", "correct horse"), ("ConfirmPassword", "correct horse"), ("Role", "Customer"));
        await Add(1, "Google", null);
        await Add(1, "Google", "account.external.email-taken");
        await Add(6, "Password", null);
        await Add(7, "Password", null);
        await Add(13, "Password", null);
        await Add(14, "Password", null);

        var page = await admin.Get("/dashboard");
        Assert.Equal(["2", "4"], page.Html.QuerySelectorAll(".totals strong").Skip(2).Take(2).Select(s => s.TextContent));
        foreach (var (link, count) in page.Html.QuerySelectorAll(".totals a").Skip(2).Take(2).Select(a => a.GetAttribute("href")!).Zip(["2 entries", "4 entries"]))
        {
            Assert.Equal(count, (await admin.Get(link)).Html.QuerySelector(".list-count")!.TextContent);
        }

        var days = page.Html.QuerySelectorAll("[aria-labelledby=new-title] .chart__day").Select(d => d.GetAttribute("aria-label")!).ToList();
        Assert.Equal(14, days.Count);
        Assert.EndsWith("2 with a password, 0 with Google", days[13]);
        Assert.EndsWith("0 with a password, 1 with Google", days[12]);
        Assert.EndsWith("1 with a password, 0 with Google", days[7]);
        Assert.EndsWith("1 with a password, 0 with Google", days[6]);
        Assert.EndsWith("1 with a password, 0 with Google", days[0]);
        Assert.Equal(6, days.Sum(d => int.Parse(d.Split(' ')[^7]) + int.Parse(d.Split(' ')[^3])));
        Assert.DoesNotContain("Failed", page.Html.QuerySelector("[aria-labelledby=new-title]")!.TextContent);

        // Every registration there is, and nothing else.
        var all = page.Html.QuerySelector("[aria-labelledby=people-title] a.link")!.GetAttribute("href")!;
        Assert.Equal("7 entries", (await admin.Get(all)).Html.QuerySelector(".list-count")!.TextContent);
    }

    private Task Add(int daysAgo, string method, string? reason) => site.Db(db =>
    {
        db.Activities.Add(ActivityEntry.Create(DateTimeOffset.UtcNow.AddDays(-daysAgo), ActivityKind.SignUp, reason, null, "x@example.test", method, null, null, null));
        return db.SaveChangesAsync();
    });
}
