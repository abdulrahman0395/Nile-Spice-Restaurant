using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NileSpice.Domain.Users;

namespace NileSpice.IntegrationTests;

[Collection("site")]
public class AccountTests(Site site)
{
    private static string NewEmail() => $"{Guid.NewGuid():N}@example.test";

    [Fact]
    public async Task Nobody_can_make_themselves_an_admin()
    {
        var email = NewEmail();
        var browser = site.Open();

        await browser.Register(email, ("RoleId", "1"), ("Role", "Owner"), ("Roles", "Owner"), ("Id", "1"), ("IsAdmin", "true"));

        Assert.Equal(["Customer"], await site.RolesOf(email));
        Assert.StartsWith("/account/denied", (await browser.Get("/menu/add")).Location);
    }

    [Fact]
    public async Task Passwords_are_stored_hashed()
    {
        var email = NewEmail();
        await site.Open().Register(email);

        var stored = await site.Db(db => db.Users.Where(u => u.Email == email).Select(u => u.PasswordHash).SingleAsync());

        Assert.True(stored!.Length > 60);
        Assert.DoesNotContain("correct horse", stored);
    }

    [Fact]
    public async Task An_email_can_only_be_used_once()
    {
        var email = NewEmail();
        await site.Open().Register(email);

        var second = await site.Open().Register(email.ToUpperInvariant());

        Assert.Equal(["This email already has an account"], second.Errors);
    }

    [Fact]
    public async Task Registering_checks_every_field()
    {
        var page = await site.Open().Send("/account/register",
            ("FullName", ""), ("Email", "nope"), ("BirthDate", ""), ("Password", "short"), ("ConfirmPassword", "other"), ("Photo", ""));
        Assert.Equal(
            ["Enter a valid email", "Enter your date of birth", "Enter your name", "The passwords don't match", "Use at least 8 characters"],
            page.Errors.Order(StringComparer.Ordinal));

        page = await site.Open().Send("/account/register", ("FullName", "A"), ("Email", NewEmail()), ("BirthDate", "2999-01-01"),
            ("Password", "correct horse"), ("ConfirmPassword", "correct horse"));
        Assert.Equal(["This date of birth can't be right"], page.Errors);
    }

    [Fact]
    public async Task A_photo_link_is_ignored_when_registering()
    {
        var email = NewEmail();
        await site.Open().Register(email, ("Photo", "https://example.test/me.jpg"));

        Assert.Null(await site.Db(db => db.Users.Where(u => u.Email == email).Select(u => u.Photo).SingleAsync()));
        Assert.Empty((await site.Open().Get("/account/register")).Html.QuerySelectorAll("input[name=Photo]"));
    }

    [Theory]
    [InlineData("/account/sign-in", 1)]
    [InlineData("/account/register", 2)]
    [InlineData("/account/reset-password?email=a@b.test&token=x", 2)]
    [InlineData("/account/password", 3)]
    [InlineData("/team/add", 2)]
    [InlineData("/team/{manager}/edit", 1)]
    public async Task Every_password_field_has_its_own_show_button(string path, int fields)
    {
        var browser = path is "/account/password" || path.StartsWith("/team") ? await site.OpenAsOwner() : site.Open();
        var html = (await browser.Get(await site.Link(path))).Html;

        var inputs = html.QuerySelectorAll("input[type=password]");
        Assert.Equal(fields, inputs.Length);
        Assert.Equal(fields, html.QuerySelectorAll(".password__show").Length);
        Assert.All(inputs, input =>
        {
            var button = input.ParentElement!.QuerySelector("button.password__show")!;
            Assert.Equal(("button", "false", "Show the password"), (button.GetAttribute("type"), button.GetAttribute("aria-pressed"), button.GetAttribute("aria-label")));

            // It does nothing until the script runs.
            Assert.True(button.HasAttribute("hidden"));
        });
    }

    [Fact]
    public async Task Signing_in_needs_the_right_password()
    {
        var wrong = await site.Open().SignIn(Site.Customer, "wrong-password");
        var unknown = await site.Open().SignIn(NewEmail(), "wrong-password");

        // The same answer for both, so nobody can find out which emails have accounts.
        Assert.Equal(["The email, mobile number or password is wrong."], wrong.Errors);
        Assert.Equal(wrong.Errors, unknown.Errors);
    }

    [Fact]
    public async Task Five_wrong_tries_lock_the_account()
    {
        var email = NewEmail();
        await site.Open().Register(email);

        for (var i = 0; i < 5; i++) await site.Open().SignIn(email, "wrong-password");
        var page = await site.Open().SignIn(email, "correct horse");

        Assert.StartsWith("Too many wrong tries", Assert.Single(page.Errors));
    }

    [Theory]
    [InlineData("/menu", "/menu")]
    [InlineData("https://evil.example", "/account/start")]
    [InlineData("//evil.example", "/account/start")]
    [InlineData("/\\evil.example", "/account/start")]
    public async Task After_signing_in_people_only_go_to_this_site(string returnUrl, string expected) =>
        Assert.Equal(expected, (await site.Open().SignIn(Site.Customer, Site.CustomerPassword, returnUrl)).Location);

    [Fact]
    public async Task Everyone_starts_on_the_right_page()
    {
        Assert.Equal("/staff", (await (await site.OpenAsOwner()).Get("/account/start")).Location);
        Assert.Equal("/staff", (await (await site.OpenAsWaiter()).Get("/account/start")).Location);
        Assert.Equal("/", (await (await site.OpenAsCustomer()).Get("/account/start")).Location);
    }

    [Fact]
    public async Task Signing_out_works_and_needs_a_form()
    {
        var browser = await site.OpenAsCustomer();
        Assert.Equal(405, (await browser.Get("/account/sign-out")).Code);
        Assert.Equal(200, (await browser.Get("/account/profile")).Code);

        await browser.Press("/menu", "Sign out");

        Assert.StartsWith("/account/sign-in", (await browser.Get("/account/profile")).Location);
    }

    [Fact]
    public async Task People_can_change_their_password()
    {
        var email = NewEmail();
        var browser = site.Open();
        await browser.Register(email);

        var wrong = await browser.Send("/account/password", ("HasPassword", "True"),
            ("CurrentPassword", "nope-nope"), ("NewPassword", "battery staple"), ("ConfirmPassword", "battery staple"));
        Assert.Equal(["This is not your current password"], wrong.Errors);

        // Pretending to have no password doesn't skip the check.
        var tricked = await browser.Send("/account/password", ("HasPassword", "False"),
            ("NewPassword", "battery staple"), ("ConfirmPassword", "battery staple"));
        Assert.Equal(200, tricked.Code);

        var saved = await browser.Send("/account/password", ("HasPassword", "True"),
            ("CurrentPassword", "correct horse"), ("NewPassword", "battery staple"), ("ConfirmPassword", "battery staple"));
        Assert.Equal("/account/profile", saved.Location);
        Assert.Equal(200, (await browser.Get("/account/profile")).Code);

        Assert.NotEmpty((await site.Open().SignIn(email, "correct horse")).Errors);
        Assert.Equal("/account/start", (await site.Open().SignIn(email, "battery staple")).Location);
    }

    [Fact]
    public async Task A_forgotten_password_can_be_reset_once()
    {
        var email = NewEmail();
        await site.Open().Register(email);

        var sent = await site.Open("ar").Send("/account/forgot-password", ("Email", email));
        var mail = Assert.Single(site.Emails.All, m => m.To == email);
        Assert.Equal("بُص على الإيميل بتاعك", sent.Heading);
        Assert.Equal(Domain.Common.Language.Arabic, mail.Language);
        Assert.StartsWith("https://nilespice.test/account/reset-password?", mail.Link);

        Assert.Equal("/account/sign-in", (await Reset("battery staple")).Location);
        Assert.StartsWith("This link is too old", Assert.Single((await Reset("third password")).Errors));
        Assert.Equal("/account/start", (await site.Open().SignIn(email, "battery staple")).Location);

        Task<Page> Reset(string password)
        {
            var page = new Uri(mail.Link).PathAndQuery;
            var query = System.Web.HttpUtility.ParseQueryString(new Uri(mail.Link).Query);
            return site.Open().Send(page, "/account/reset-password", ("Email", query["email"]!), ("Token", query["token"]!),
                ("NewPassword", password), ("ConfirmPassword", password));
        }
    }

    [Fact]
    public async Task A_forged_address_cannot_get_into_the_reset_email()
    {
        var email = NewEmail();
        await site.Open().Register(email);

        await site.Open("en", "evil.example").Send("/account/forgot-password", ("Email", email));

        Assert.StartsWith("https://nilespice.test/", Assert.Single(site.Emails.All, m => m.To == email).Link);
    }

    [Theory]
    [InlineData("Development", "")]
    [InlineData("Production", "")]
    [InlineData("Production", "nilespice.test")]
    [InlineData("Production", "ftp://nilespice.test")]
    public void The_site_does_not_start_without_its_own_address(string environment, string address)
    {
        using var broken = site.WithWebHostBuilder(builder => builder.UseEnvironment(environment).UseSetting("Site:PublicUrl", address));

        Assert.Throws<OptionsValidationException>(() => broken.CreateClient());
    }

    [Fact]
    public async Task A_sign_in_from_before_accounts_had_guids_signs_out()
    {
        // Such a cookie names the account by its old number.
        var options = site.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(IdentityConstants.ApplicationScheme);
        Claim[] claims = [new(ClaimTypes.NameIdentifier, "1"), new(ClaimTypes.Name, Site.Owner), new(ClaimTypes.Role, Roles.Owner)];
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(claims, IdentityConstants.ApplicationScheme)), IdentityConstants.ApplicationScheme);
        var client = site.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false, BaseAddress = new Uri("https://localhost") });
        client.DefaultRequestHeaders.Add("Cookie", $"{options.Cookie.Name}={options.TicketDataFormat.Protect(ticket)}");

        var answer = await client.GetAsync("/staff");

        Assert.Equal(HttpStatusCode.Redirect, answer.StatusCode);
        Assert.Contains("/account/sign-in", answer.Headers.Location!.ToString());
        Assert.Contains(answer.Headers.GetValues("Set-Cookie"), cookie => cookie.StartsWith($"{options.Cookie.Name}=;"));
    }

    [Fact]
    public async Task Forgot_password_does_not_reveal_who_has_an_account()
    {
        var unknown = NewEmail();

        var page = await site.Open().Send("/account/forgot-password", ("Email", unknown));

        Assert.Equal("Check your email", page.Heading);
        Assert.DoesNotContain(site.Emails.All, m => m.To == unknown);
    }

    [Theory]
    [InlineData("gmail.com")]
    [InlineData("GMAIL.COM")]
    public async Task Forgot_password_links_a_Gmail_address_to_its_inbox(string domain)
    {
        var page = await site.Open().Send("/account/forgot-password", ("Email", $"{Guid.NewGuid():N}@{domain}"));

        var inbox = Assert.Single(page.Html.QuerySelectorAll("a[target=_blank]"));
        Assert.Equal("https://mail.google.com/mail/", inbox.GetAttribute("href"));
        Assert.Equal("Open Gmail", inbox.TextContent.Trim());
        Assert.Contains("noopener", inbox.GetAttribute("rel"));
        Assert.Contains("Not there? Look in Spam.", page.Html.Body!.TextContent);
    }

    [Fact]
    public async Task Forgot_password_shows_no_inbox_for_other_addresses()
    {
        var page = await site.Open().Send("/account/forgot-password", ("Email", NewEmail()));

        Assert.Empty(page.Html.QuerySelectorAll("a[target=_blank]"));
        Assert.Contains("Not there? Look in Spam.", page.Html.Body!.TextContent);
    }

    [Fact]
    public async Task Forgot_password_names_the_inbox_in_Arabic()
    {
        var page = await site.Open("ar").Send("/account/forgot-password", ("Email", $"{Guid.NewGuid():N}@hotmail.com"));

        var inbox = Assert.Single(page.Html.QuerySelectorAll("a[target=_blank]"));
        Assert.Equal("https://outlook.live.com/mail/", inbox.GetAttribute("href"));
        Assert.Equal("افتح أوتلوك", inbox.TextContent.Trim());
        Assert.Contains("مش لاقي الإيميل؟ بُص في السبام.", page.Html.Body!.TextContent);
    }
}
