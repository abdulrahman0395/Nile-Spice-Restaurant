using Microsoft.EntityFrameworkCore;
using NileSpice.Domain.Users;

namespace NileSpice.IntegrationTests;

[Collection("site")]
public class TeamTests(Site site)
{
    [Fact]
    public async Task An_owner_adds_edits_and_removes_someone_on_the_staff()
    {
        var email = $"{Guid.NewGuid():N}@example.test";
        var admin = await site.OpenAsOwner();

        var added = await admin.Send("/team/add", ("FullName", "Hana Tarek"), ("Email", email), ("BirthDate", "1995-02-03"),
            ("Password", "first password"), ("ConfirmPassword", "first password"), ("Role", "Chef"), ("RoleId", "1"));
        Assert.Equal("/team", added.Location);
        Assert.Equal(["Chef"], await site.RolesOf(email));

        var chef = await site.OpenAs(email, "first password");
        Assert.Equal("Welcome, Hana Tarek", (await chef.Get("/staff")).Heading);
        Assert.Equal(200, (await chef.Get("/menu/add")).Code);

        var id = await site.Db(db => db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync());
        var edited = await admin.Send($"/team/{id}/edit", ("FullName", "Hana T."), ("Email", email), ("BirthDate", "1995-02-03"),
            ("NewPassword", "second password"));
        Assert.Equal("/team", edited.Location);
        Assert.NotEmpty((await site.Open().SignIn(email, "first password")).Errors);
        await site.OpenAs(email, "second password");

        // An empty password keeps the current one.
        await admin.Send($"/team/{id}/edit", ("FullName", "Hana T."), ("Email", email), ("BirthDate", "1995-02-03"), ("NewPassword", ""));
        await site.OpenAs(email, "second password");

        Assert.Equal("/team", (await admin.Press("/team", "Delete Hana T.")).Location);
        Assert.NotEmpty((await site.Open().SignIn(email, "second password")).Errors);
    }

    [Fact]
    public async Task The_team_pages_only_touch_the_rest_of_the_staff()
    {
        var admin = await site.OpenAsOwner();
        var others = await site.Db(db => db.Users.Where(u => u.Email == Site.Owner || u.Email == Site.Customer).Select(u => u.Id).ToListAsync());

        foreach (var id in others)
        {
            Assert.Equal(404, (await admin.Get($"/team/{id}")).Code);
            Assert.Equal(404, (await admin.Get($"/team/{id}/edit")).Code);
            Assert.Equal(404, (await admin.Send("/team", $"/team/{id}/delete")).Code);
            Assert.Equal(404, (await admin.Send("/team", $"/team/{id}/edit", ("FullName", "X"), ("Email", "x@example.test"), ("BirthDate", "1995-02-03"))).Code);
        }

        Assert.Equal(2, others.Count);
        Assert.Equal(2, await site.Db(db => db.Users.CountAsync(u => others.Contains(u.Id) && u.FullName != "X")));
    }

    [Theory]
    [InlineData(Roles.Waiter)]
    [InlineData(Roles.Chef)]
    [InlineData(Roles.Host)]
    public async Task The_crew_see_the_team_and_each_role_but_no_buttons(string role)
    {
        var page = await (await site.OpenAsStaff(role)).Get("/team");

        Assert.Equal(
            ["Demo Admin Owner", "Mariam Adel Manager", "Salma Fathy Host", "Youssef Nabil Chef", "Omar Saeed Waiter"],
            page.Html.QuerySelectorAll(".person").Select(p => $"{p.QuerySelector("h2")!.TextContent.Trim()} {p.QuerySelector(".person__role")!.TextContent.Trim()}"));
        Assert.Empty(page.Html.QuerySelectorAll("main form, main .btn"));
    }
}
