using Microsoft.EntityFrameworkCore;
using NileSpice.Domain.Activities;

namespace NileSpice.IntegrationTests;

[Collection("site")]
public class PhoneTests(Site site)
{
    private const string Problem = "Enter a mobile number like 01012345678, or start with + and the country code";
    private const string Taken = "This mobile number already has an account";
    private const string Failed = "The email, mobile number or password is wrong.";

    [Fact]
    public async Task People_give_change_and_clear_their_number()
    {
        var number = Number.New();
        var email = NewEmail();
        var browser = site.Open();
        await browser.Register(email, ("Phone", number.Typed));
        Assert.Equal(number.Kept, await PhoneOf(email));
        Assert.Contains(number.Shown, (await browser.Get("/account/profile")).Text);
        Assert.Contains("Change your mobile number", (await browser.Get("/account/profile")).Text);
        Assert.Empty((await browser.Get("/account/phone")).Html.QuerySelectorAll("input[type=file]"));
        Assert.Equal(number.Shown, (await browser.Get("/account/phone")).Html.QuerySelector("input[name=Phone]")!.GetAttribute("value"));

        // Saving what the form shows changes nothing.
        Assert.Equal("/account/profile", (await browser.Send("/account/phone", ("Phone", number.Shown))).Location);
        Assert.Equal(number.Kept, await PhoneOf(email));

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

        var admin = await site.OpenAsOwner();
        (string, string)[] person = [("FullName", "Phone Person"), ("Email", NewEmail()), ("BirthDate", "1999-05-30"), ("Phone", "nope")];
        Assert.Equal([Problem], (await admin.Send("/team/add", [.. person, ("Password", "correct horse"), ("ConfirmPassword", "correct horse")])).Errors);
        Assert.Equal([Problem], (await admin.Send(await site.Link("/team/{manager}/edit"), person)).Errors);
    }

    [Fact]
    public async Task An_admin_sets_and_sees_employee_numbers()
    {
        var (number, second, third) = (Number.New(), Number.New("12"), Number.New("15"));
        var email = NewEmail();
        var admin = await site.OpenAsOwner();
        (string, string)[] person = [("FullName", "Phone Person"), ("Email", email), ("BirthDate", "1999-05-30")];
        await admin.Send("/team/add", [.. person, ("Phone", number.Typed), ("Password", "correct horse"), ("ConfirmPassword", "correct horse")]);
        var id = await IdOf(email);
        Assert.Equal(number.Kept, await PhoneOf(email));
        Assert.Equal("tel:" + number.Kept, (await admin.Get($"/team/{id}")).Html.QuerySelector("a[href^='tel:']")!.GetAttribute("href"));
        Assert.Contains(number.Shown, (await admin.Get($"/dashboard/users/{id}")).Text);
        Assert.Equal(number.Shown, (await admin.Get($"/team/{id}/edit")).Html.QuerySelector("input[name=Phone]")!.GetAttribute("value"));

        // Other employees don't see it.
        Assert.DoesNotContain(number.Shown, (await (await site.OpenAsWaiter()).Get("/team")).Text);

        // The admin can change it, and the employee can too.
        await admin.Send($"/team/{id}/edit", [.. person, ("Phone", second.Typed)]);
        Assert.Equal(second.Kept, await PhoneOf(email));
        await (await site.OpenAs(email, "correct horse")).Send("/account/phone", ("Phone", third.Typed));
        Assert.Equal(third.Kept, await PhoneOf(email));
        await admin.Press("/team", "Delete Phone Person");
    }

    [Fact]
    public async Task A_proven_number_has_to_be_proven_again_after_it_changes()
    {
        var number = Number.New();
        var email = NewEmail();
        var browser = site.Open();
        await browser.Register(email, ("Phone", number.Typed));
        await site.Db(db => db.Users.Where(u => u.Email == email).ExecuteUpdateAsync(set => set.SetProperty(u => u.PhoneNumberConfirmed, true)));

        await browser.Send("/account/phone", ("Phone", number.Shown));
        Assert.True(await IsProven());

        await browser.Send("/account/phone", ("Phone", Number.New("12").Typed));
        Assert.False(await IsProven());

        Task<bool> IsProven() => site.Db(db => db.Users.Where(u => u.Email == email).Select(u => u.PhoneNumberConfirmed).SingleAsync());
    }

    [Fact]
    public async Task Editing_a_profile_only_changes_that_profile()
    {
        var (number, second) = (Number.New(), Number.New("12"));
        var email = NewEmail();
        var browser = site.Open();
        await browser.Register(email, ("Phone", number.Typed));
        var admin = await site.Db(db => db.Users.Where(u => u.Email == Site.Owner).Select(u => new { u.Id, u.Photo }).SingleAsync());

        await browser.Send("/account/phone", ("Phone", second.Typed), ("Id", admin.Id.ToString()), ("UserId", admin.Id.ToString()),
            ("Email", Site.Owner), ("FullName", "Hacked"), ("Role", "Owner"), ("PhoneNumberConfirmed", "true"));

        Assert.Equal(second.Kept, await PhoneOf(email));
        Assert.Null(await PhoneOf(Site.Owner));
        Assert.Equal(["Customer"], await site.RolesOf(email));
        Assert.False(await site.Db(db => db.Users.AnyAsync(u => u.FullName == "Hacked" || u.PhoneNumberConfirmed)));
    }

    [Fact]
    public async Task People_sign_in_with_their_number_too()
    {
        var number = Number.New();
        var email = NewEmail();
        await site.Open().Register(email, ("Phone", number.Typed));

        // However they type it.
        var digits = number.Kept[3..];
        foreach (var typed in (string[])[number.Typed, number.Shown, "0" + digits, " 0020-" + digits, ArabicDigits("0" + digits)])
        {
            Assert.Equal("/account/start", (await site.Open().SignIn(typed, "correct horse")).Location);
        }

        // The same answer as for a wrong email.
        Assert.Equal([Failed], (await site.Open().SignIn(number.Typed, "wrong-password")).Errors);
        Assert.Equal([Failed], (await site.Open().SignIn(Number.New().Typed, "correct horse")).Errors);
        Assert.Equal([Failed], (await site.Open().SignIn("010", "correct horse")).Errors);
        Assert.Equal(["اكتب الإيميل أو رقم الموبايل بتاعك"], (await site.Open("ar").SignIn("", "correct horse")).Errors);

        // A number the account no longer has doesn't open it.
        await (await site.OpenAs(email, "correct horse")).Send("/account/phone", ("Phone", ""));
        Assert.Equal([Failed], (await site.Open().SignIn(number.Typed, "correct horse")).Errors);
    }

    [Fact]
    public async Task Two_accounts_never_share_a_number()
    {
        var number = Number.New();
        var first = NewEmail();
        await site.Open().Register(first, ("Phone", number.Typed));

        // However it is typed.
        Assert.Equal([Taken], (await site.Open().Register(NewEmail(), ("Phone", number.Shown))).Errors);
        Assert.Equal(["رقم الموبايل ده ليه حساب قبل كده"], (await site.Open("ar").Register(NewEmail(), ("Phone", number.Typed))).Errors);

        var second = NewEmail();
        var browser = site.Open();
        await browser.Register(second);
        Assert.Equal([Taken], (await browser.Send("/account/phone", ("Phone", number.Typed))).Errors);

        var admin = await site.OpenAsOwner();
        Assert.Equal([Taken], (await admin.Fill($"/dashboard/users/{await IdOf(second)}/edit", ("Phone", number.Typed))).Errors);
        (string, string)[] employee = [("FullName", "Phone Person"), ("Email", NewEmail()), ("BirthDate", "1999-05-30"), ("Phone", number.Typed)];
        Assert.Equal([Taken], (await admin.Send("/team/add", [.. employee, ("Password", "correct horse"), ("ConfirmPassword", "correct horse")])).Errors);
        Assert.Equal([Taken], (await admin.Fill(await site.Link("/team/{manager}/edit"), ("Phone", number.Typed))).Errors);
        Assert.Null(await PhoneOf(second));

        // Once its account lets it go, someone else can have it.
        await (await site.OpenAs(first, "correct horse")).Send("/account/phone", ("Phone", ""));
        Assert.Equal("/account/profile", (await browser.Send("/account/phone", ("Phone", number.Typed))).Location);
        Assert.Equal(number.Kept, await PhoneOf(second));
    }

    [Fact]
    public async Task Numbers_stay_out_of_the_history()
    {
        var (number, second, unknown) = (Number.New(), Number.New("12"), Number.New());
        var email = NewEmail();
        var browser = site.Open();
        await browser.Register(email, ("Phone", number.Typed));
        await browser.Send("/account/phone", ("Phone", second.Typed));
        await site.Open().SignIn(second.Typed, "correct horse");
        await site.Open().SignIn(second.Typed, "wrong-password");

        // Signing in with a number is saved under the account's email, like any other sign-in.
        Assert.Equal(["SignUp ok", "EditProfile ok", "SignIn ok", "SignIn account.sign-in.failed"], await site.History(email));

        // A try with a number nobody has is saved without anyone's details.
        await site.Open().SignIn(unknown.Typed, "correct horse");
        var last = await site.Db(db => db.Activities.OrderBy(a => a.Id).LastAsync());
        Assert.Equal((ActivityKind.SignIn, "account.sign-in.failed", null, null), (last.Kind, last.Reason, last.UserId, last.Email));

        var everything = string.Join(' ', await site.Db(async db => (await db.Activities.ToListAsync())
            .SelectMany(a => new[] { a.Email, a.Subject, a.Reason, a.Method, a.Device, a.IpAddress })));
        Assert.All((Number[])[number, second, unknown], n => Assert.DoesNotContain(n.Kept[3..], everything));
    }

    private static string NewEmail() => $"{Guid.NewGuid():N}@example.test";

    private static string ArabicDigits(string text) => string.Concat(text.Select(c => (char)('٠' + (c - '0'))));

    private Task<string?> PhoneOf(string email) => site.Db(db => db.Users.Where(u => u.Email == email).Select(u => u.PhoneNumber).SingleAsync());

    private Task<Guid> IdOf(string email) => site.Db(db => db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync());

    /// <summary>One number, the way people type it, the way it is saved, and the way the site shows it.</summary>
    private sealed record Number(string Typed, string Kept, string Shown)
    {
        public static Number New(string network = "10")
        {
            var digits = Site.NewPhone(network)[3..];
            return new($"0{network}{digits[0]} {digits[1..4]} {digits[4..]}", $"+20{network}{digits}", $"+20 {network} {digits[..4]} {digits[4..]}");
        }
    }
}
