using Microsoft.EntityFrameworkCore;
using NileSpice.Domain.Users;

namespace NileSpice.IntegrationTests;

/// <summary>Owners manage every account. These tests have a site of their own.</summary>
public class PeopleTests(Site site) : IClassFixture<Site>
{
    private const string Blocked = "This account is locked. Ask the restaurant to open it.";
    private const string Password = "correct horse";

    [Theory]
    [InlineData(Roles.Owner, "/staff")]
    [InlineData(Roles.Manager, "/staff")]
    [InlineData(Roles.Host, "/staff")]
    [InlineData(Roles.Chef, "/staff")]
    [InlineData(Roles.Waiter, "/staff")]
    [InlineData(Roles.Customer, "/")]
    public async Task An_owner_adds_an_account_of_any_kind(string role, string start)
    {
        var admin = await site.OpenAsOwner();
        var email = NewEmail();

        var added = await Add(admin, email, role);
        Assert.Equal($"/dashboard/users/{await IdOf(email)}", added.Location);
        Assert.Contains("Hana Tarek has an account now.", (await admin.Get(added.Location!)).Text);
        Assert.Equal([role], await site.RolesOf(email));

        var person = await site.OpenAs(email, Password);
        Assert.Equal(start, (await person.Get("/account/start")).Location);
    }

    [Fact]
    public async Task A_bad_new_account_is_refused()
    {
        var admin = await site.OpenAsOwner();
        var email = NewEmail();

        // The old names are gone.
        Assert.Equal(["Choose a role"], (await Add(admin, email, "Admin")).Errors);
        Assert.Equal(["Choose a role"], (await Add(admin, email, "Employee")).Errors);
        Assert.Equal(["Choose a role"], (await Add(admin, email, "")).Errors);
        Assert.Equal(["This email already has an account"], (await Add(admin, Site.Customer, Roles.Waiter)).Errors);
        Assert.Equal(["The passwords don't match"], (await admin.Fill("/dashboard/users/add", ("FullName", "X"), ("Email", email), ("BirthDate", "1995-02-03"), ("Password", Password), ("ConfirmPassword", "other horse"))).Errors);
        Assert.False(await site.Db(db => db.Users.AnyAsync(u => u.Email == email)));
    }

    [Fact]
    public async Task An_admin_edits_anyone()
    {
        var admin = await site.OpenAsOwner();
        var (email, other) = (NewEmail(), NewEmail());
        await Add(admin, email, "Customer");
        var id = await IdOf(email);

        // Someone who joined with Google has no date of birth, and that's fine.
        var phone = Site.NewPhone();
        Assert.Equal($"/dashboard/users/{id}", (await admin.Fill($"/dashboard/users/{id}/edit", ("FullName", "Hana T."), ("Email", other), ("BirthDate", ""), ("Phone", phone))).Location);
        var person = await site.Db(db => db.Users.SingleAsync(u => u.Id == id));
        Assert.Equal(("Hana T.", other, null, "+2" + phone), (person.FullName, person.Email, person.BirthDate, person.PhoneNumber));
        await site.OpenAs(other, Password);

        await admin.Fill($"/dashboard/users/{id}/edit", ("NewPassword", "another horse"));
        Assert.NotEmpty((await site.Open().SignIn(other, Password)).Errors);
        await site.OpenAs(other, "another horse");

        Assert.Equal(["This email already has an account"], (await admin.Fill($"/dashboard/users/{id}/edit", ("Email", Site.Owner))).Errors);
        Assert.NotEmpty((await admin.Fill($"/dashboard/users/{id}/edit", ("BirthDate", "2999-01-01"))).Errors);
        Assert.NotEmpty((await admin.Fill($"/dashboard/users/{id}/edit", ("NewPassword", "short"))).Errors);
        Assert.Equal(404, (await admin.Get($"/dashboard/users/{Guid.NewGuid()}/edit")).Code);
    }

    [Fact]
    public async Task A_new_role_opens_and_closes_doors()
    {
        var admin = await site.OpenAsOwner();
        var email = NewEmail();
        await Add(admin, email, "Customer");
        var id = await IdOf(email);

        Assert.Equal($"/dashboard/users/{id}", (await Role(admin, id, Roles.Manager)).Location);
        Assert.Contains("Hana Tarek has a new role now.", (await admin.Get($"/dashboard/users/{id}")).Text);
        Assert.Equal(["Manager"], await site.RolesOf(email));
        var person = await site.OpenAs(email, Password);
        Assert.Equal(200, (await person.Get("/site")).Code);

        await Role(admin, id, Roles.Waiter);
        Assert.Equal(["Waiter"], await site.RolesOf(email));
        Assert.StartsWith("/account/denied", (await (await site.OpenAs(email, Password)).Get("/site")).Location);

        await Role(admin, id, "Admin");
        Assert.Equal(["Waiter"], await site.RolesOf(email));
        Assert.Contains("Choose a role", (await admin.Get("/staff")).Text);
        Assert.Equal(404, (await Role(admin, Guid.NewGuid(), Roles.Owner)).Code);
    }

    [Fact]
    public async Task An_owner_who_was_just_demoted_cannot_manage_accounts_with_an_old_cookie()
    {
        var admin = await site.OpenAsOwner();
        var email = NewEmail();
        await Add(admin, email, Roles.Owner);
        var id = await IdOf(email);
        var demoted = await site.OpenAs(email, Password);

        // The cookie still says owner.
        await Role(admin, id, "Customer");
        var victim = await IdOf(Site.Waiter);
        foreach (var action in new[] { "lock", "unlock", "delete", "role" })
        {
            Assert.StartsWith("/account/sign-in", (await demoted.Send("/", $"/dashboard/users/{victim}/{action}", ("role", "Customer"))).Location);
        }

        Assert.StartsWith("/account/sign-in", (await demoted.Send("/", $"/dashboard/users/{id}/role", ("role", Roles.Owner))).Location);
        Assert.StartsWith("/account/sign-in", (await demoted.Send("/", $"/dashboard/users/{victim}/edit", ("FullName", "Hacked"), ("Email", Site.Waiter))).Location);
        Assert.StartsWith("/account/sign-in", (await demoted.Send("/", "/dashboard/users/add", ("FullName", "Hacked"), ("Email", NewEmail()), ("BirthDate", "1995-02-03"),
            ("Password", Password), ("ConfirmPassword", Password), ("Role", Roles.Owner))).Location);

        // Nor the team, the menu, the courses or the site.
        var dish = await site.Db(db => db.Dishes.OrderBy(d => d.Id).Select(d => d.Id).FirstAsync());
        Assert.StartsWith("/account/sign-in", (await demoted.Send("/", $"/team/{victim}/edit", ("FullName", "Hacked"))).Location);
        Assert.StartsWith("/account/sign-in", (await demoted.Send("/", $"/menu/{dish}/edit", ("NameEn", "Hacked"), ("IngredientsEn", "x"), ("Price", "1"), ("CourseId", "1"), ("Photo", "/a.jpg"))).Location);
        Assert.StartsWith("/account/sign-in", (await demoted.Send("/", $"/team/{victim}/delete")).Location);
        Assert.StartsWith("/account/sign-in", (await demoted.Send("/", $"/menu/{dish}/delete")).Location);
        Assert.StartsWith("/account/sign-in", (await demoted.Send("/", "/menu/courses", ("NameEn", "Hacked"))).Location);
        Assert.StartsWith("/account/sign-in", (await demoted.Send("/", "/site/dishes", ("Count", "1"))).Location);
        Assert.False(await site.Db(db => db.Courses.AnyAsync(c => c.Name.English == "Hacked")));
        Assert.True(await site.Db(db => db.Dishes.AnyAsync(d => d.Id == dish && d.Name.English != "Hacked")));

        Assert.Equal(["Customer"], await site.RolesOf(email));
        Assert.Equal(["Waiter"], await site.RolesOf(Site.Waiter));
        Assert.False(await site.Db(db => db.Users.AnyAsync(u => u.FullName == "Hacked")));
        Assert.Null(await site.Db(db => db.Users.Where(u => u.Id == victim).Select(u => u.LockoutEnd).SingleAsync()));
    }

    [Fact]
    public async Task A_stolen_session_cannot_outlive_a_new_password()
    {
        var owner = site.Open();
        var email = NewEmail();
        await owner.Register(email);
        var id = await IdOf(email);
        await owner.SendOwnPhoto(EditingTests.Draw());
        var thief = await site.OpenAs(email, "correct horse");
        await owner.Send("/account/password", "/account/password", ("CurrentPassword", "correct horse"), ("NewPassword", Password), ("ConfirmPassword", Password));

        foreach (var action in new[] { "/account/photo/delete", "/account/phone", "/account/password" })
        {
            var refused = await thief.Send("/", action, ("Phone", "01012345678"), ("CurrentPassword", Password),
                ("NewPassword", "thief horse"), ("ConfirmPassword", "thief horse"), ("HasPassword", "true"));
            Assert.StartsWith("/account/sign-in", refused.Location);
        }

        var person = await site.Db(db => db.Users.SingleAsync(u => u.Id == id));
        Assert.NotNull(person.Photo);
        Assert.Null(person.PhoneNumber);
        await site.OpenAs(email, Password);

        // The owner, who changed the password, goes on as before.
        Assert.Equal("/account/profile", (await owner.Send("/", "/account/photo/delete")).Location);
        Assert.Null(await site.Db(db => db.Users.Where(u => u.Id == id).Select(u => u.Photo).SingleAsync()));
    }

    [Fact]
    public async Task An_owners_own_email_needs_their_password()
    {
        var email = NewEmail();
        await Add(await site.OpenAsOwner(), email, Roles.Owner);
        var id = await IdOf(email);
        var admin = await site.OpenAs(email, Password);
        var edit = $"/dashboard/users/{id}/edit";
        var other = NewEmail();

        foreach (var password in new[] { "", "wrong horse" })
        {
            Assert.Equal(["This is not your current password"], (await admin.Fill(edit, ("Email", other), ("CurrentPassword", password))).Errors);
        }

        // The rest doesn't, and capitals don't make it another email.
        Assert.Equal($"/dashboard/users/{id}", (await admin.Fill(edit, ("FullName", "Boss Two"), ("Email", email.ToUpperInvariant()))).Location);
        Assert.Equal(id, await IdOf(email));

        Assert.Equal($"/dashboard/users/{id}", (await admin.Fill(edit, ("Email", other), ("CurrentPassword", Password))).Location);
        Assert.Equal(id, await IdOf(other));
        Assert.Equal("Welcome, Boss Two", (await admin.Get("/staff")).Heading);

        // Only Google, so there is no password to ask for yet.
        await site.Db(db => db.Users.Where(u => u.Id == id).ExecuteUpdateAsync(s => s.SetProperty(u => u.PasswordHash, (string?)null)));
        Assert.Equal(["Add a password from your profile first. Then you can change your email."], (await admin.Fill(edit, ("Email", email))).Errors);

        // Another person's page has no such field.
        Assert.Null((await admin.Get($"/dashboard/users/{await IdOf(Site.Waiter)}/edit")).Html.QuerySelector("[name=CurrentPassword]"));
        await site.RemovePerson(other);
    }

    [Fact]
    public async Task Nobody_can_shut_themselves_out()
    {
        var admin = await site.OpenAsOwner();
        var me = await IdOf(Site.Owner);

        foreach (var action in new[] { "lock", "unlock", "delete", "role" })
        {
            var page = await admin.Send("/staff", $"/dashboard/users/{me}/{action}", ("role", "Customer"));
            Assert.Equal($"/dashboard/users/{me}", page.Location);
            Assert.Contains("You can only do this to other accounts, not your own.", (await admin.Get("/staff")).Text);
        }

        Assert.Equal(["Owner"], await site.RolesOf(Site.Owner));
        Assert.Null(await site.Db(db => db.Users.Where(u => u.Id == me).Select(u => u.LockoutEnd).SingleAsync()));

        // Their page shows only the edit button.
        var own = await admin.Get($"/dashboard/users/{me}");
        Assert.Contains("This is your own account.", own.Text);
        Assert.Empty(own.Html.QuerySelectorAll("main form[action^='/dashboard/users']"));

        // Their own password needs the current one, on the profile page.
        Assert.Null((await admin.Get($"/dashboard/users/{me}/edit")).Html.QuerySelector("[name=NewPassword]"));
        Assert.Equal(["Change your own password from your profile."], (await admin.Fill($"/dashboard/users/{me}/edit", ("NewPassword", "another horse"))).Errors);
        await site.OpenAsOwner();

        // The rest of their details they can change, and stay signed in.
        await admin.Fill($"/dashboard/users/{me}/edit", ("FullName", "Boss"));
        Assert.Equal("Welcome, Boss", (await admin.Get("/staff")).Heading);
        await admin.Fill($"/dashboard/users/{me}/edit", ("FullName", "Demo Admin"));
    }

    [Fact]
    public async Task A_locked_account_stays_shut_until_an_admin_opens_it()
    {
        var admin = await site.OpenAsOwner();
        var email = NewEmail();
        await Add(admin, email, "Customer");
        var id = await IdOf(email);

        Assert.Equal($"/dashboard/users/{id}", (await admin.Press($"/dashboard/users/{id}", "Lock the account")).Location);
        Assert.Contains("Hana Tarek can't sign in anymore.", (await admin.Get($"/dashboard/users/{id}")).Text);
        Assert.Equal([Blocked], (await site.Open().SignIn(email, Password)).Errors);
        Assert.Equal(["SignIn account.blocked"], await site.History(email));

        // A wrong password gets the same answer, so nobody can use a locked account to guess its password.
        Assert.Equal([Blocked], (await site.Open().SignIn(email, "wrong password")).Errors);

        // A new password, from the person or from an admin, doesn't open it.
        await site.Open().Send("/account/forgot-password", ("Email", email));
        var link = new Uri(site.Emails.All.Last(e => e.To == email).Link);
        var query = System.Web.HttpUtility.ParseQueryString(link.Query);
        var reset = await site.Open().Send(link.PathAndQuery, "/account/reset-password", ("Email", query["email"]!), ("Token", query["token"]!),
            ("NewPassword", "reset horse"), ("ConfirmPassword", "reset horse"));
        Assert.Equal("/account/sign-in", reset.Location);
        Assert.Equal([Blocked], (await site.Open().SignIn(email, "reset horse")).Errors);
        await admin.Fill($"/dashboard/users/{id}/edit", ("NewPassword", "admin horse"));
        Assert.Equal([Blocked], (await site.Open().SignIn(email, "admin horse")).Errors);

        Assert.Contains("Locked now", (await admin.Get($"/dashboard/users/{id}")).Text);
        Assert.Equal($"/dashboard/users/{id}", (await admin.Press($"/dashboard/users/{id}", "Let them sign in again")).Location);
        Assert.Contains("Hana Tarek can sign in again.", (await admin.Get($"/dashboard/users/{id}")).Text);
        await site.OpenAs(email, "admin horse");
    }

    [Theory]
    [InlineData("lock")]
    [InlineData("role")]
    [InlineData("delete")]
    public async Task A_session_that_is_already_open_ends_too(string action)
    {
        var (admin, person, email) = (site.Open(), site.Open(), NewEmail());
        await admin.SignIn(Site.Owner, Site.OwnerPassword);
        await Add(admin, email, Roles.Waiter);
        await person.SignIn(email, Password);
        Assert.Equal(200, (await person.Get("/team")).Code);

        await admin.Send("/staff", $"/dashboard/users/{await IdOf(email)}/{action}", ("role", Roles.Owner));

        // The top bar doesn't keep the name of someone who isn't signed in anymore.
        var bar = (await person.Get("/")).Html;
        Assert.Null(bar.QuerySelector(".account-link"));
        Assert.NotNull(bar.QuerySelector("#site-nav a[href='/account/sign-in']"));
        Assert.StartsWith("/account/sign-in", (await person.Get("/account/profile")).Location);
        Assert.Equal(200, (await admin.Get("/site")).Code);
    }

    [Fact]
    public async Task Deleting_an_account_takes_its_photo_but_leaves_its_ratings()
    {
        var admin = await site.OpenAsOwner();
        var email = NewEmail();
        await Add(admin, email, "Customer");
        var id = await IdOf(email);
        var dish = await site.Db(db => db.Dishes.Select(d => d.Id).FirstAsync());
        var person = await site.OpenAs(email, Password);
        await person.Send("/menu", $"/menu/{dish}/rate", ("stars", "5"));
        Assert.Equal(1, await site.Db(db => db.Ratings.CountAsync(r => r.UserId == id)));
        await person.SendOwnPhoto(EditingTests.Draw());
        var photo = await site.Db(db => db.Users.Where(u => u.Id == id).Select(u => u.Photo).SingleAsync());
        Assert.True(site.HasPhoto(photo!));

        Assert.Equal("/dashboard/users", (await admin.Press($"/dashboard/users/{id}", "Delete the account")).Location);
        Assert.Contains("Hana Tarek's account is deleted.", (await admin.Get("/dashboard/users")).Text);
        Assert.False(await site.Db(db => db.Users.AnyAsync(u => u.Id == id)));
        Assert.False(site.HasPhoto(photo!));
        var left = await site.Db(db => db.Ratings.SingleAsync());
        Assert.Equal((dish, null, 5), (left.DishId, left.UserId, left.Stars));
        await site.Db(db => db.Ratings.ExecuteDeleteAsync());
        Assert.Equal(["The email, mobile number or password is wrong."], (await site.Open().SignIn(email, Password)).Errors);
        Assert.Equal(404, (await admin.Send("/staff", $"/dashboard/users/{id}/delete")).Code);
    }

    [Fact]
    public async Task The_history_names_the_person_and_what_happened()
    {
        var admin = await site.OpenAsOwner();
        var email = NewEmail();
        await Add(admin, email, "Customer", "Salma Zaki");
        var id = await IdOf(email);
        await admin.Fill($"/dashboard/users/{id}/edit");
        await Role(admin, id, Roles.Waiter);
        await admin.Press($"/dashboard/users/{id}", "Lock the account");
        await admin.Press($"/dashboard/users/{id}", "Let them sign in again");
        await admin.Press($"/dashboard/users/{id}", "Delete the account");

        var entries = await site.Db(db => db.Activities.Where(a => a.Subject == "Salma Zaki").OrderBy(a => a.Id).ToListAsync());
        Assert.Equal(
            ["AddPerson ok", "EditPerson ok", "ChangeRole ok", "LockPerson ok", "UnlockPerson ok", "DeletePerson ok"], entries.Select(Site.Describe));
        Assert.All(entries, e => Assert.Equal(Site.Owner, e.Email));
    }

    private static string NewEmail() => $"{Guid.NewGuid():N}@example.test";

    private Task<Guid> IdOf(string email) => site.Db(db => db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync());

    private static Task<Page> Role(Browser admin, Guid id, string role) => admin.Send("/staff", $"/dashboard/users/{id}/role", ("role", role));

    private static Task<Page> Add(Browser admin, string email, string role, string name = "Hana Tarek") => admin.Fill("/dashboard/users/add",
        ("FullName", name), ("Email", email), ("BirthDate", "1995-02-03"), ("Password", Password), ("ConfirmPassword", Password), ("Role", role));
}
