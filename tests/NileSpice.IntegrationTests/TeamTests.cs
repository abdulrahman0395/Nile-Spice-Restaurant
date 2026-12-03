using Microsoft.EntityFrameworkCore;

namespace NileSpice.IntegrationTests;

[Collection("site")]
public class TeamTests(Site site)
{
    [Fact]
    public async Task An_admin_manages_an_employee()
    {
        var email = $"{Guid.NewGuid():N}@example.test";
        var admin = await site.OpenAsAdmin();

        var added = await admin.Send("/team/add", ("FullName", "Hana Tarek"), ("Email", email), ("BirthDate", "1995-02-03"),
            ("Password", "first password"), ("ConfirmPassword", "first password"), ("Role", "Admin"), ("RoleId", "1"));
        Assert.Equal("/team", added.Location);
        Assert.Equal(["Employee"], await site.RolesOf(email));

        var employee = await site.OpenAs(email, "first password");
        Assert.Equal("Welcome, Hana Tarek", (await employee.Get("/staff")).Heading);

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
    public async Task The_team_pages_only_touch_employees()
    {
        var admin = await site.OpenAsAdmin();
        var others = await site.Db(db => db.Users.Where(u => u.Email == Site.Admin || u.Email == Site.Customer).Select(u => u.Id).ToListAsync());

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

    [Fact]
    public async Task Employees_see_the_team_but_no_buttons()
    {
        var page = await (await site.OpenAsEmployee()).Get("/team");

        Assert.Contains("Youssef Nabil", page.Text);
        Assert.Empty(page.Html.QuerySelectorAll("main form, main .btn"));
    }
}
