using Microsoft.EntityFrameworkCore;

namespace NileSpice.IntegrationTests;

/// <summary>The real Google code in ASP.NET Core, talking to a stand-in server.</summary>
[Collection("site")]
public class ExternalSignInTests(Site site)
{
    private sealed record Person(string Key, string Name, string Email)
    {
        public static Person New() => new(Guid.NewGuid().ToString("N"), "Nour Samir", $"{Guid.NewGuid():N}@example.test");
    }

    [Fact]
    public async Task A_new_person_gets_a_customer_account()
    {
        var person = Person.New();
        var browser = site.Open();

        Assert.Equal("/account/external-callback?returnUrl=%2Fmenu", await ComeBack(browser, person, "/menu"));
        Assert.Equal("/account/complete?returnUrl=%2Fmenu", (await browser.Get("/account/external-callback?returnUrl=%2Fmenu")).Location);

        var form = await browser.Get("/account/complete?returnUrl=%2Fmenu");
        Assert.Equal((person.Name, person.Email), (Value(form, "FullName"), Value(form, "Email")));

        var missing = await Complete(browser, person.Email, birthDate: "");
        Assert.Equal(["Enter your date of birth"], missing.Errors);
        Assert.StartsWith("Enter a mobile number", Assert.Single((await Complete(browser, person.Email, phone: "nope")).Errors));

        var phone = Site.NewPhone();
        Assert.Equal("/menu", (await Complete(browser, person.Email, phone: phone)).Location);
        Assert.Equal("+2" + phone, await site.Db(db => db.Users.Where(u => u.Email == person.Email).Select(u => u.PhoneNumber).SingleAsync()));
        Assert.Equal(["Customer"], await site.RolesOf(person.Email));
        Assert.Contains(person.Email, (await browser.Get("/account/profile")).Text);

        // Next time they go straight in.
        var later = site.Open();
        await ComeBack(later, person, "/menu");
        Assert.Equal("/menu", (await later.Get("/account/external-callback?returnUrl=%2Fmenu")).Location);
        Assert.Equal(200, (await later.Get("/account/profile")).Code);

        // Going to the form is not a sign-in yet, so there is one sign-up and one sign-in.
        Assert.Equal(["SignUp ok", "SignIn ok"], await site.History(person.Email));
        Assert.True(await site.Db(db => db.Activities.Where(a => a.Email == person.Email).AllAsync(a => a.Method == "Google")));
        Assert.NotNull(await site.Db(db => db.Users.Where(u => u.Email == person.Email).Select(u => u.LastSignInAt).SingleAsync()));

        var found = await (await site.OpenAsOwner()).Get($"/dashboard/users?q={person.Email}&method=Google");
        Assert.Equal(["Google"], found.Html.QuerySelectorAll(".log tbody .way").Select(w => w.TextContent.Trim()));
    }

    [Fact]
    public async Task Someone_elses_account_cannot_be_taken_over_by_email()
    {
        var thief = Person.New() with { Email = Site.Owner };
        var browser = site.Open();
        await ComeBack(browser, thief);

        Assert.StartsWith("/account/complete", (await browser.Get("/account/external-callback")).Location);
        var refused = await Complete(browser, Site.Owner);

        Assert.StartsWith("This email already has an account", Assert.Single(refused.Errors));
        Assert.StartsWith("/account/sign-in", (await browser.Get("/account/profile")).Location);
        Assert.False(await site.Db(db => db.UserLogins.AnyAsync(l => l.ProviderKey == thief.Key)));

        // The attempt shows up in the admin's own history.
        Assert.Contains("SignUp account.external.email-taken", await site.History(Site.Owner));
    }

    [Fact]
    public async Task The_email_comes_from_Google_and_not_from_the_form()
    {
        var person = Person.New();
        var typed = Person.New().Email;
        var browser = site.Open();
        await ComeBack(browser, person);
        await browser.Get("/account/external-callback");

        Assert.NotNull((await browser.Get("/account/complete")).Html.QuerySelector("input[name=Email][readonly]"));
        Assert.Equal("/menu", (await Complete(browser, typed)).Location);

        Assert.Equal(["Customer"], await site.RolesOf(person.Email));
        Assert.False(await site.Db(db => db.Users.AnyAsync(u => u.Email == typed)));
    }

    [Theory]
    [InlineData("\"email_verified\":false,")]
    [InlineData("")]
    public async Task An_email_Google_did_not_confirm_is_refused(string verified)
    {
        var person = Person.New();
        var browser = site.Open();
        await ComeBack(browser, person, verified: verified);

        Assert.Equal("/account/sign-in", (await browser.Get("/account/external-callback")).Location);
        Assert.Contains("That account has no confirmed email", (await browser.Get("/account/sign-in")).Text);
        Assert.Equal("/account/sign-in", (await browser.Get("/account/complete")).Location);

        Assert.False(await site.Db(db => db.Users.AnyAsync(u => u.Email == person.Email)));
        Assert.True(await site.Db(db => db.Activities.AnyAsync(a => a.Method == "Google" && a.Reason == "account.external.unconfirmed")));
    }

    // Someone makes an account with another person's email and connects their own Google to it.
    [Fact]
    public async Task Resetting_the_password_throws_out_a_stranger()
    {
        var stranger = Person.New();
        var email = Person.New().Email;
        var browser = site.Open();
        await browser.Register(email);

        // In a second window, the stranger is halfway through connecting another Google account.
        var second = Person.New();
        var window = site.Open();
        await window.SignIn(email, "correct horse");
        await ComeBack(window, second, connect: true);

        await Connect(browser, stranger);
        Assert.True(await HasLogin(stranger));

        await Reset(email);
        await window.Get("/account/connect-callback");

        Assert.False(await HasLogin(stranger));
        Assert.False(await HasLogin(second));
        var later = site.Open();
        await ComeBack(later, stranger);
        Assert.StartsWith("/account/complete", (await later.Get("/account/external-callback")).Location);
    }

    [Fact]
    public async Task Resetting_the_password_keeps_the_owners_Google()
    {
        // Made with Google, so Google has already confirmed the email.
        var person = Person.New();
        var browser = site.Open();
        await ComeBack(browser, person);
        await Complete(browser, person.Email);
        await Reset(person.Email);

        Assert.True(await HasLogin(person));
        Assert.Equal("/account/start", (await site.Open().SignIn(person.Email, "battery staple")).Location);

        // Made with a password, proven by a first reset, then connected.
        var other = Person.New();
        await site.Open().Register(other.Email);
        await Reset(other.Email);
        var owner = site.Open();
        await owner.SignIn(other.Email, "battery staple");
        await Connect(owner, other);
        await Reset(other.Email);

        Assert.True(await HasLogin(other));
    }

    [Fact]
    public async Task A_bad_reset_link_changes_nothing()
    {
        var person = Person.New();
        var browser = site.Open();
        await browser.Register(person.Email);
        await Connect(browser, person);

        await site.Open().Send("/account/reset-password?email=a&token=b", "/account/reset-password", ("Email", person.Email), ("Token", "made-up"),
            ("NewPassword", "battery staple"), ("ConfirmPassword", "battery staple"));

        Assert.True(await HasLogin(person));
        Assert.False(await site.Db(db => db.Users.Where(u => u.Email == person.Email).Select(u => u.EmailConfirmed).SingleAsync()));
    }

    [Fact]
    public async Task A_locked_account_cannot_get_in_through_the_provider_either()
    {
        var person = Person.New();
        var browser = site.Open();
        await ComeBack(browser, person);
        await Complete(browser, person.Email);
        await site.Db(db => db.Users.Where(u => u.Email == person.Email)
            .ExecuteUpdateAsync(set => set.SetProperty(u => u.LockoutEnd, DateTimeOffset.UtcNow.AddMinutes(5)).SetProperty(u => u.LockoutEnabled, true)));

        var later = site.Open();
        await ComeBack(later, person);
        Assert.Equal("/account/sign-in", (await later.Get("/account/external-callback")).Location);

        Assert.Equal(["SignUp ok", "SignIn account.locked"], await site.History(person.Email));
    }

    [Fact]
    public async Task A_signed_in_person_can_connect_and_disconnect()
    {
        var person = Person.New();
        var browser = site.Open();
        await browser.Register(person.Email);

        Assert.Equal("/account/connect-callback", await ComeBack(browser, person, connect: true));
        Assert.Equal("/account/profile", (await browser.Get("/account/connect-callback")).Location);
        Assert.Contains("Google connected.", (await browser.Get("/account/profile")).Text);

        var other = site.Open();
        await ComeBack(other, person);
        Assert.Equal("/account/start", (await other.Get("/account/external-callback")).Location);

        await browser.Press("/account/profile", "Disconnect");
        Assert.Contains("Google disconnected.", (await browser.Get("/account/profile")).Text);
        Assert.False(await site.Db(db => db.UserLogins.AnyAsync(l => l.ProviderKey == person.Key)));
        Assert.Equal(["SignUp ok", "ConnectLogin ok", "SignIn ok", "DisconnectLogin ok"], await site.History(person.Email));
    }

    [Fact]
    public async Task Cancelling_while_connecting_is_recorded_for_that_person()
    {
        var email = Person.New().Email;
        var browser = site.Open();
        await browser.Register(email);
        var state = await Leave(browser, "", connect: true);

        await browser.Get($"/signin-google?error=access_denied&state={Uri.EscapeDataString(state)}");

        Assert.Equal(["SignUp ok", "ConnectLogin account.external.failed"], await site.History(email));
    }

    [Fact]
    public async Task A_provider_account_belongs_to_one_profile()
    {
        var person = Person.New();
        var first = site.Open();
        await first.Register(person.Email);
        await ComeBack(first, person, connect: true);
        await first.Get("/account/connect-callback");

        var second = site.Open();
        await second.Register(Person.New().Email);
        await ComeBack(second, person, connect: true);
        await second.Get("/account/connect-callback");

        Assert.Contains("already connected to another profile", (await second.Get("/account/profile")).Text);
    }

    [Fact]
    public async Task The_last_way_to_sign_in_cannot_be_removed()
    {
        var person = Person.New();
        var browser = site.Open();
        await ComeBack(browser, person);
        await Complete(browser, person.Email);

        await browser.Press("/account/profile", "Disconnect");
        Assert.Contains("Add a password first", (await browser.Get("/account/profile")).Text);

        await browser.Send("/account/password", ("NewPassword", "correct horse"), ("ConfirmPassword", "correct horse"));
        await browser.Press("/account/profile", "Disconnect");
        Assert.Contains("Google disconnected.", (await browser.Get("/account/profile")).Text);
        Assert.Equal("/account/start", (await site.Open().SignIn(person.Email, "correct horse")).Location);
    }

    [Fact]
    public async Task Pressing_cancel_at_the_provider_is_fine()
    {
        var browser = site.Open();
        var state = await Leave(browser, "", connect: false);

        var back = await browser.Get($"/signin-google?error=access_denied&state={Uri.EscapeDataString(state)}");
        var page = await browser.Get(back.Location!);

        Assert.StartsWith("/account/sign-in", back.Location);
        Assert.StartsWith("That sign-in didn't finish", Assert.Single(page.Errors));
        Assert.True(await site.Db(db => db.Activities.AnyAsync(a => a.Method == "Google" && a.Email == null && a.Reason == "account.external.failed")));
    }

    [Fact]
    public async Task A_made_up_reply_is_refused()
    {
        site.Provider.UserJson = "{}";
        var back = await site.Open().Get("/signin-google?code=x&state=made-up");

        Assert.StartsWith("/account/sign-in", back.Location);
        Assert.Equal("/account/sign-in", (await site.Open().Get("/account/external-callback")).Location);
        Assert.Equal("/account/sign-in", (await site.Open().Get("/account/complete")).Location);
    }

    [Fact]
    public async Task An_unknown_provider_is_not_found() =>
        Assert.Equal(404, (await site.Open().Send("/account/sign-in", "/account/external/Nothing")).Code);

    [Fact]
    public async Task The_register_page_has_a_working_button_too() =>
        Assert.StartsWith("https://accounts.google.com/", (await site.Open().Press("/account/register", "Continue with Google")).Location);

    private static string? Value(Page page, string field) => page.Html.QuerySelector($"input[name={field}]")?.GetAttribute("value");

    private Task<bool> HasLogin(Person person) => site.Db(db => db.UserLogins.AnyAsync(l => l.ProviderKey == person.Key));

    private async Task Connect(Browser browser, Person person)
    {
        await ComeBack(browser, person, connect: true);
        await browser.Get("/account/connect-callback");
    }

    private async Task Reset(string email)
    {
        await site.Open().Send("/account/forgot-password", ("Email", email));
        var link = new Uri(site.Emails.All.Last(m => m.To == email).Link);
        var query = System.Web.HttpUtility.ParseQueryString(link.Query);
        var done = await site.Open().Send(link.PathAndQuery, "/account/reset-password", ("Email", query["email"]!), ("Token", query["token"]!),
            ("NewPassword", "battery staple"), ("ConfirmPassword", "battery staple"));
        Assert.Equal("/account/sign-in", done.Location);
    }

    private static Task<Page> Complete(Browser browser, string email, string birthDate = "1999-05-30", string phone = "") => browser.Send(
        "/account/complete", ("FullName", "Nour Samir"), ("Email", email), ("BirthDate", birthDate), ("Phone", phone), ("ReturnUrl", "/menu"));

    /// <summary>Presses the button and returns the secret state the site sent along.</summary>
    private static async Task<string> Leave(Browser browser, string returnUrl, bool connect)
    {
        var start = connect
            ? await browser.Press("/account/profile", "Connect")
            : await browser.Press($"/account/sign-in?returnUrl={Uri.EscapeDataString(returnUrl)}", "Continue with Google");
        var target = new Uri(start.Location!);
        Assert.Equal("accounts.google.com", target.Host);

        var query = System.Web.HttpUtility.ParseQueryString(target.Query);
        Assert.Equal("https://localhost/signin-google", query["redirect_uri"]);
        return query["state"]!;
    }

    /// <summary>Leaves for the provider, signs in there, and returns where the site goes next.</summary>
    private async Task<string?> ComeBack(Browser browser, Person person, string returnUrl = "", bool connect = false, string verified = "\"email_verified\":true,")
    {
        var state = await Leave(browser, returnUrl, connect);
        site.Provider.UserJson = $$"""
            {"id":"{{person.Key}}","sub":"{{person.Key}}","name":"{{person.Name}}","email":"{{person.Email}}",{{verified}}
             "picture":"https://example.test/p.jpg"}
            """;
        return (await browser.Get($"/signin-google?code=code&state={Uri.EscapeDataString(state)}")).Location;
    }
}

public sealed class SiteWithoutKeys : Site
{
    protected override bool WithProviderKeys => false;
}

public class ExternalSignInWithoutKeysTests(SiteWithoutKeys site) : IClassFixture<SiteWithoutKeys>
{
    [Fact]
    public async Task The_buttons_are_hidden_and_do_nothing()
    {
        Assert.DoesNotContain("Continue with", (await site.Open().Get("/account/sign-in")).Text);
        Assert.DoesNotContain("Continue with", (await site.Open().Get("/account/register")).Text);
        Assert.Equal(404, (await site.Open().Send("/account/sign-in", "/account/external/Google")).Code);
    }
}
