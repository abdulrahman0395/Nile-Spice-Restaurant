using Microsoft.EntityFrameworkCore;
using NileSpice.Domain.Users;

namespace NileSpice.IntegrationTests;

/// <summary>What managers and chefs may and may not do. These tests have a site of their own.</summary>
public class RoleTests(Site site) : IClassFixture<Site>
{
    private const string Password = "correct horse";

    [Fact]
    public async Task A_manager_adds_edits_and_removes_the_crew_but_nobody_above()
    {
        var manager = await site.OpenAsStaff(Roles.Manager);

        // The buttons are only next to the crew.
        var team = (await manager.Get("/team")).Html.QuerySelectorAll(".person")
            .Select(p => (Role: p.QuerySelector(".person__role")!.TextContent.Trim(), Buttons: p.QuerySelector(".row-actions") is not null)).ToList();
        Assert.Equal(["Owner", "Manager", "Host", "Chef", "Waiter"], team.Select(p => p.Role).Distinct());
        Assert.All(team, p => Assert.Equal((p.Role, p.Role is "Host" or "Chef" or "Waiter"), (p.Role, p.Buttons)));

        // The owner and the manager themselves can't be opened, changed or removed from here.
        foreach (var id in new[] { await IdOf(Site.Owner), await IdOf(Site.Manager) })
        {
            Assert.Equal(404, (await manager.Get($"/team/{id}")).Code);
            Assert.Equal(404, (await manager.Get($"/team/{id}/edit")).Code);
            Assert.Equal(404, (await manager.Send("/team", $"/team/{id}/edit", ("FullName", "Hacked"), ("Email", "x@example.test"), ("BirthDate", "1995-02-03"))).Code);
            Assert.Equal(404, (await manager.Send("/team", $"/team/{id}/delete")).Code);
        }

        Assert.Equal(200, (await manager.Get($"/team/{await IdOf(Site.Chef)}")).Code);

        // New people join the crew, never above it.
        Assert.Equal([Roles.Waiter, Roles.Chef, Roles.Host],
            (await manager.Get("/team/add")).Html.QuerySelectorAll("select[name=Role] option").Select(o => o.GetAttribute("value")));
        foreach (var role in new[] { Roles.Owner, Roles.Manager, Roles.Customer })
        {
            Assert.NotEqual("/team", (await AddToTeam(manager, NewEmail(), role, "Refused Person")).Location);
        }

        Assert.False(await site.Db(db => db.Users.AnyAsync(u => u.FullName == "Refused Person")));

        var email = NewEmail();
        Assert.Equal("/team", (await AddToTeam(manager, email, Roles.Host, "Nour Said")).Location);
        Assert.Equal(["Host"], await site.RolesOf(email));
        Assert.Equal("/team", (await manager.Press("/team", "Delete Nour Said")).Location);
        Assert.False(await site.Db(db => db.Users.AnyAsync(u => u.Email == email)));
        Assert.Equal(["Owner"], await site.RolesOf(Site.Owner));
        Assert.False(await site.Db(db => db.Users.AnyAsync(u => u.FullName == "Hacked")));
    }

    [Fact]
    public async Task A_manager_moves_people_only_between_crew_roles_and_locks_only_the_crew_and_customers()
    {
        var owner = await site.OpenAsOwner();
        var (crew, guest, other) = (NewEmail(), NewEmail(), NewEmail());
        await AddAccount(owner, crew, Roles.Waiter);
        await AddAccount(owner, guest, Roles.Customer);
        await AddAccount(owner, other, Roles.Manager);
        var manager = await site.OpenAsStaff(Roles.Manager);

        // Between the crew roles, yes. The page only offers those.
        var id = await IdOf(crew);
        Assert.Equal([Roles.Host, Roles.Chef, Roles.Waiter],
            (await manager.Get($"/dashboard/users/{id}")).Html.QuerySelectorAll("select[name=role] option").Select(o => o.GetAttribute("value")));
        Assert.Equal($"/dashboard/users/{id}", (await Role(manager, id, Roles.Chef)).Location);
        Assert.Equal(["Chef"], await site.RolesOf(crew));

        // Up to manager or owner, out to customer, or a customer onto the staff: no.
        foreach (var (email, role) in new[]
                 {
                     (crew, Roles.Manager), (crew, Roles.Owner), (crew, Roles.Customer), (guest, Roles.Waiter),
                     (other, Roles.Waiter), (Site.Owner, Roles.Waiter)
                 })
        {
            Assert.StartsWith("/account/denied", (await Role(manager, await IdOf(email), role)).Location);
        }

        Assert.Equal(["Chef", "Customer", "Manager", "Owner"],
            [.. await site.RolesOf(crew), .. await site.RolesOf(guest), .. await site.RolesOf(other), .. await site.RolesOf(Site.Owner)]);

        // The crew and customers can be locked and let back in.
        foreach (var email in new[] { crew, guest })
        {
            var who = await IdOf(email);
            Assert.Equal($"/dashboard/users/{who}", (await manager.Send("/staff", $"/dashboard/users/{who}/lock")).Location);
            Assert.True(await IsLocked(email));
            Assert.Equal($"/dashboard/users/{who}", (await manager.Send("/staff", $"/dashboard/users/{who}/unlock")).Location);
            Assert.False(await IsLocked(email));
        }

        // Managers and owners can't, and their page says so instead of offering buttons.
        foreach (var email in new[] { other, Site.Owner })
        {
            var who = await IdOf(email);
            Assert.StartsWith("/account/denied", (await manager.Send("/staff", $"/dashboard/users/{who}/lock")).Location);
            Assert.StartsWith("/account/denied", (await manager.Send("/staff", $"/dashboard/users/{who}/unlock")).Location);
            Assert.False(await IsLocked(email));

            var page = await manager.Get($"/dashboard/users/{who}");
            Assert.Contains("Only an owner can change this account.", page.Text);
            Assert.Empty(page.Html.QuerySelectorAll("main form"));
        }

        // Nor do they edit or delete anyone from these pages.
        Assert.Null((await manager.Get($"/dashboard/users/{id}")).Html.QuerySelector($"main a[href='/dashboard/users/{id}/edit'], main form[action$='/delete']"));
        foreach (var email in new[] { crew, guest, other }) await site.RemovePerson(email);
    }

    [Fact]
    public async Task A_manager_keeps_the_site_but_not_its_look_or_the_history()
    {
        var manager = await site.OpenAsStaff(Roles.Manager);
        var owner = await site.OpenAsOwner();

        // The look and its words are the owner's.
        Assert.Null((await manager.Get("/site")).Html.QuerySelector("main a[href='/site/look']"));
        Assert.NotNull((await owner.Get("/site")).Html.QuerySelector("main a[href='/site/look']"));
        const string Name = "main a[href='/site/words/edit?area=Page&key=Nile%20%26%20Spice']";
        Assert.Null((await manager.Get("/site/words?q=Nile")).Html.QuerySelector(Name));
        Assert.NotNull((await owner.Get("/site/words?q=Nile")).Html.QuerySelector(Name));
        Assert.Equal(404, (await manager.Send("/site/words", "/site/words/edit",
            ("area", "Page"), ("key", "Nile & Spice"), ("English", "Hacked"), ("Arabic", "Hacked"))).Code);
        Assert.StartsWith("/account/denied", (await manager.Send("/site", "/site/reset", ("part", "Look"))).Location);
        Assert.False(await site.Db(db => db.SiteWords.AnyAsync()));

        // The rest of the site is theirs to change.
        Assert.Equal("/site/words", (await manager.Fill("/site/words/edit?area=Page&key=Our%20story", ("English", "Our tale"))).Location);
        Assert.True(await site.Db(db => db.SiteWords.AnyAsync()));
        await site.Db(db => db.SiteWords.ExecuteDeleteAsync());

        // They see who signed up and who is locked, but not who did what.
        var dashboard = await manager.Get("/dashboard");
        Assert.NotNull(dashboard.Html.QuerySelector("#people-title"));
        Assert.Null(dashboard.Html.QuerySelector("#recent-title"));
        Assert.Null(dashboard.Html.QuerySelector("a[href='/dashboard/activity']"));
        Assert.Null((await manager.Get($"/dashboard/users/{await IdOf(Site.Chef)}")).Html.QuerySelector("#history-title"));
        Assert.NotNull((await owner.Get($"/dashboard/users/{await IdOf(Site.Chef)}")).Html.QuerySelector("#history-title"));
    }

    [Fact]
    public async Task A_chef_keeps_the_menu_but_not_its_prices()
    {
        var chef = await site.OpenAsStaff(Roles.Chef);
        var dish = await site.Db(db => db.Dishes.AsNoTracking().OrderBy(d => d.Id).FirstAsync());

        // The price shows, but only to read.
        var edit = await chef.Get($"/menu/{dish.Id}/edit");
        Assert.NotNull(edit.Html.QuerySelector("input[name=Price][readonly]"));
        Assert.Contains("Only the owner or a manager can change the price.", edit.Text);

        // Everything else they can change.
        Assert.Equal("/menu", (await EditDish(chef, dish.Id, "Chef's koshari", dish.Price)).Location);
        Assert.Equal(("Chef's koshari", dish.Price), await site.Db(db => db.Dishes.Where(d => d.Id == dish.Id).Select(d => ValueTuple.Create(d.Name.English, d.Price)).SingleAsync()));

        // A new price sent anyway is refused, and nothing else is saved with it.
        var raised = await EditDish(chef, dish.Id, "Dear koshari", dish.Price + 5);
        Assert.Equal(["Only the owner or a manager can change the price"], raised.Errors);
        Assert.Equal(("Chef's koshari", dish.Price), await site.Db(db => db.Dishes.Where(d => d.Id == dish.Id).Select(d => ValueTuple.Create(d.Name.English, d.Price)).SingleAsync()));

        // A photo from another site is the owner's or a manager's to pick. One already there stays when the chef saves.
        var outside = await EditDish(chef, dish.Id, "Chef's koshari", dish.Price, "https://example.com/koshari.jpg");
        Assert.Equal(["Only the owner or a manager can use a photo from another site. Upload it instead."], outside.Errors);
        Assert.Equal("/img/a.jpg", await site.Db(db => db.Dishes.Where(d => d.Id == dish.Id).Select(d => d.Photo).SingleAsync()));
        Assert.Equal("/menu", (await EditDish(await site.OpenAsStaff(Roles.Manager), dish.Id, "Chef's koshari", dish.Price, "https://example.com/koshari.jpg")).Location);
        Assert.Equal("/menu", (await EditDish(chef, dish.Id, "Koshari again", dish.Price, "https://example.com/koshari.jpg")).Location);
        Assert.Equal("https://example.com/koshari.jpg", await site.Db(db => db.Dishes.Where(d => d.Id == dish.Id).Select(d => d.Photo).SingleAsync()));
        Assert.Equal(["Only the owner or a manager can use a photo from another site. Upload it instead."],
            (await chef.Send("/menu/add", ("NameEn", "Outside dish"), ("IngredientsEn", "x"), ("Price", "75"), ("CourseId", "2"), ("Photo", "https://example.com/x.jpg"))).Errors);
        Assert.Contains("A path on this site, such as", (await chef.Get($"/menu/{dish.Id}/edit")).Text);

        // Nor through a path a browser would read as another site.
        Assert.Equal(["Enter a web address that starts with https://, or a path that starts with /"], (await EditDish(chef, dish.Id, "Koshari again", dish.Price, "/\t/example.com/x.jpg")).Errors);
        Assert.Equal("https://example.com/koshari.jpg", await site.Db(db => db.Dishes.Where(d => d.Id == dish.Id).Select(d => d.Photo).SingleAsync()));

        // Deleting takes the ratings too, so it's not theirs either.
        Assert.Empty((await chef.Get("/menu")).Html.QuerySelectorAll("form[action$='/delete']"));
        Assert.StartsWith("/account/denied", (await chef.Send("/menu", $"/menu/{dish.Id}/delete")).Location);
        Assert.True(await site.Db(db => db.Dishes.AnyAsync(d => d.Id == dish.Id)));

        // A new dish gets its first price from them.
        Assert.Equal("/menu", (await chef.Send("/menu/add", ("NameEn", "Chef's special"), ("IngredientsEn", "x"), ("Price", "75"), ("CourseId", "2"), ("Photo", "/img/a.jpg"))).Location);
        Assert.Equal(75, await site.Db(db => db.Dishes.Where(d => d.Name.English == "Chef's special").Select(d => d.Price).SingleAsync()));

        // And the bookings are not their business.
        Assert.Null((await chef.Get("/staff")).Html.QuerySelector("main a[href^='/bookings']"));
    }

    private static string NewEmail() => $"{Guid.NewGuid():N}@example.test";

    private Task<Guid> IdOf(string email) => site.Db(db => db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync());

    private Task<bool> IsLocked(string email) => site.Db(db => db.Users.AnyAsync(u => u.Email == email && u.LockoutEnd > DateTimeOffset.UtcNow));

    private static Task<Page> Role(Browser browser, Guid id, string role) => browser.Send("/staff", $"/dashboard/users/{id}/role", ("role", role));

    private static Task<Page> EditDish(Browser browser, int id, string name, int price, string photo = "/img/a.jpg") => browser.Send($"/menu/{id}/edit",
        ("NameEn", name), ("IngredientsEn", "x"), ("Price", price.ToString()), ("CourseId", "2"), ("Photo", photo));

    private static Task<Page> AddToTeam(Browser browser, string email, string role, string name) => browser.Send("/team/add",
        ("FullName", name), ("Email", email), ("BirthDate", "1995-02-03"), ("Password", Password), ("ConfirmPassword", Password), ("Role", role));

    private static Task<Page> AddAccount(Browser owner, string email, string role) => owner.Fill("/dashboard/users/add",
        ("FullName", "Hana Tarek"), ("Email", email), ("BirthDate", "1995-02-03"), ("Password", Password), ("ConfirmPassword", Password), ("Role", role));
}
