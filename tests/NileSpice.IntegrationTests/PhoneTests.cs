using Microsoft.EntityFrameworkCore;

namespace NileSpice.IntegrationTests;

[Collection("site")]
public class PhoneTests(Site site)
{
    private const string Typed = "0101 234 5678";
    private const string Kept = "+201012345678";
    private const string Shown = "+20 10 1234 5678";
    private const string Problem = "Enter a mobile number like 01012345678, or start with + and the country code";

    [Fact]
    public async Task People_give_change_and_clear_their_number()
    {
        var email = NewEmail();
        var browser = site.Open();
        await browser.Register(email, ("Phone", Typed));
        Assert.Equal(Kept, await PhoneOf(email));
        Assert.Contains(Shown, (await browser.Get("/account/profile")).Text);
        Assert.Contains("Change your mobile number", (await browser.Get("/account/profile")).Text);
        Assert.Empty((await browser.Get("/account/phone")).Html.QuerySelectorAll("input[type=file]"));
        Assert.Equal(Shown, (await browser.Get("/account/phone")).Html.QuerySelector("input[name=Phone]")!.GetAttribute("value"));

        // Saving what the form shows changes nothing.
        Assert.Equal("/account/profile", (await browser.Send("/account/phone", ("Phone", Shown))).Location);
        Assert.Equal(Kept, await PhoneOf(email));

        Assert.Equal("/account/profile", (await browser.Send("/account/phone", ("Phone", "+966 50 123 4567"))).Location);
        Assert.Equal("+966501234567", await PhoneOf(email));

        Assert.Equal([Problem], (await browser.Send("/account/phone", ("Phone", "12345"))).Errors);
        Assert.Equal("+966501234567", await PhoneOf(email));

        Assert.Equal("/account/profile", (await browser.Send("/account/phone", ("Phone", " "))).Location);
        Assert.Null(await PhoneOf(email));
        Assert.Contains("Add your mobile number", (await browser.Get("/account/profile")).Text);
    }

    [Fact]
    public async Task It_is_optional_and_checked_everywhere()
    {
        var email = NewEmail();
        Assert.Equal([Problem], (await site.Open().Register(email, ("Phone", "0223456789"))).Errors);
        Assert.Equal(["Use at most 40 characters"], (await site.Open().Register(email, ("Phone", new string('1', 41)))).Errors);
        Assert.Equal(["اكتب رقم موبايل زي 01012345678، أو ابدأ بعلامة + وكود البلد"], (await site.Open("ar").Register(email, ("Phone", "nope"))).Errors);

        await site.Open().Register(email);
        Assert.Null(await PhoneOf(email));

        var admin = await site.OpenAsAdmin();
        (string, string)[] person = [("FullName", "Phone Person"), ("Email", NewEmail()), ("BirthDate", "1999-05-30"), ("Phone", "nope")];
        Assert.Equal([Problem], (await admin.Send("/team/add", [.. person, ("Password", "correct horse"), ("ConfirmPassword", "correct horse")])).Errors);
        Assert.Equal([Problem], (await admin.Send("/team/2/edit", person)).Errors);
    }

    [Fact]
    public async Task An_admin_sets_and_sees_employee_numbers()
    {
        var email = NewEmail();
        var admin = await site.OpenAsAdmin();
        (string, string)[] person = [("FullName", "Phone Person"), ("Email", email), ("BirthDate", "1999-05-30")];
        await admin.Send("/team/add", [.. person, ("Phone", Typed), ("Password", "correct horse"), ("ConfirmPassword", "correct horse")]);
        var id = await site.Db(db => db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync());
        Assert.Equal(Kept, await PhoneOf(email));
        Assert.Equal("tel:" + Kept, (await admin.Get($"/team/{id}")).Html.QuerySelector("a[href^='tel:']")!.GetAttribute("href"));
        Assert.Contains(Shown, (await admin.Get($"/dashboard/users/{id}")).Text);
        Assert.Equal(Shown, (await admin.Get($"/team/{id}/edit")).Html.QuerySelector("input[name=Phone]")!.GetAttribute("value"));

        // Other employees don't see it.
        Assert.DoesNotContain(Shown, (await (await site.OpenAsEmployee()).Get("/team")).Text);

        // The admin can change it, and the employee can too.
        await admin.Send($"/team/{id}/edit", [.. person, ("Phone", "01212345678")]);
        Assert.Equal("+201212345678", await PhoneOf(email));
        await (await site.OpenAs(email, "correct horse")).Send("/account/phone", ("Phone", "01512345678"));
        Assert.Equal("+201512345678", await PhoneOf(email));
        await admin.Press("/team", "Delete Phone Person");
    }

    [Fact]
    public async Task A_proven_number_has_to_be_proven_again_after_it_changes()
    {
        var email = NewEmail();
        var browser = site.Open();
        await browser.Register(email, ("Phone", Typed));
        await site.Db(db => db.Users.Where(u => u.Email == email).ExecuteUpdateAsync(set => set.SetProperty(u => u.PhoneNumberConfirmed, true)));

        await browser.Send("/account/phone", ("Phone", Shown));
        Assert.True(await IsProven());

        await browser.Send("/account/phone", ("Phone", "01212345678"));
        Assert.False(await IsProven());

        Task<bool> IsProven() => site.Db(db => db.Users.Where(u => u.Email == email).Select(u => u.PhoneNumberConfirmed).SingleAsync());
    }

    [Fact]
    public async Task Editing_a_profile_only_changes_that_profile()
    {
        var email = NewEmail();
        var browser = site.Open();
        await browser.Register(email, ("Phone", Typed));
        var admin = await site.Db(db => db.Users.Where(u => u.Email == Site.Admin).Select(u => new { u.Id, u.Photo }).SingleAsync());

        await browser.Send("/account/phone", ("Phone", "01212345678"), ("Id", admin.Id.ToString()), ("UserId", admin.Id.ToString()),
            ("Email", Site.Admin), ("FullName", "Hacked"), ("Role", "Admin"), ("PhoneNumberConfirmed", "true"));

        Assert.Equal("+201212345678", await PhoneOf(email));
        Assert.Null(await PhoneOf(Site.Admin));
        Assert.Equal(["Customer"], await site.RolesOf(email));
        Assert.False(await site.Db(db => db.Users.AnyAsync(u => u.FullName == "Hacked" || u.PhoneNumberConfirmed)));
    }

    [Fact]
    public async Task Numbers_stay_out_of_the_history()
    {
        var email = NewEmail();
        var browser = site.Open();
        await browser.Register(email, ("Phone", Typed));
        await browser.Send("/account/phone", ("Phone", "01212345678"));

        var everything = string.Join(' ', await site.Db(async db => (await db.Activities.ToListAsync())
            .SelectMany(a => new[] { a.Email, a.Subject, a.Reason, a.Method, a.Device, a.IpAddress })));
        Assert.DoesNotContain("1012345678", everything);
        Assert.DoesNotContain("1212345678", everything);
    }

    private static string NewEmail() => $"{Guid.NewGuid():N}@example.test";

    private Task<string?> PhoneOf(string email) => site.Db(db => db.Users.Where(u => u.Email == email).Select(u => u.PhoneNumber).SingleAsync());
}
