using AngleSharp.Html.Parser;
using AngleSharp.Dom;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NileSpice.Application.Abstractions;
using NileSpice.Application.Bookings;
using NileSpice.Domain.Bookings;
using NileSpice.Domain.Common;
using NileSpice.Domain.Restaurant;
using NileSpice.Domain.Site;
using SkiaSharp;

namespace NileSpice.IntegrationTests;

/// <summary>Admins change the site itself. These tests have a site of their own, and each puts back what it changed.</summary>
public class EditingTests(Site site) : IClassFixture<Site>, IAsyncLifetime
{
    private static readonly byte[] Photo = Draw();

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        var admin = await site.OpenAsOwner();
        foreach (var part in Enum.GetNames<SitePart>()) await admin.Send("/site", "/site/reset", ("part", part));
        Assert.False(await site.Db(db => db.SiteParts.AnyAsync()));
        Assert.False(await site.Db(db => db.SiteWords.AnyAsync()));
        Assert.Equal(0, site.CountPhotos());
    }

    // ---- Opening hours

    [Fact]
    public async Task New_opening_hours_show_to_guests_in_both_languages()
    {
        var admin = await site.OpenAsOwner();
        Assert.Equal("10:00", Value(await admin.Get("/site/hours"), "Days[0].From"));
        Assert.Equal("02:00", Value(await admin.Get("/site/hours"), "Days[4].To"));

        var saved = await admin.Fill("/site/hours",
            ("Days[0].IsOpen", "false"), ("Days[1].From", "09:30"), ("Days[1].To", "01:15"),
            ("Words[2].English", "Day off"), ("Words[2].Arabic", "أجازة"));
        Assert.Equal("/site", saved.Location);
        Assert.Contains("Saved. Guests see it now.", (await admin.Get("/site")).Text);

        var english = await site.Open().Get("/");
        Assert.Equal(["Monday Day off", "Tuesday 9:30 AM to 1:15 AM", "Wednesday 10:00 AM to 11:00 PM"], Rows(english)[..3]);
        Assert.Equal(["الاتنين أجازة", "التلات من ٩:٣٠ ص لـ ١:١٥ ص"], Rows(await site.Open("ar").Get("/"))[..2].Select(r => r.Replace("لحد", "لـ")));

        // The script on the page gets the same week, Sunday first.
        var week = english.Html.QuerySelector("[data-hours]")!.GetAttribute("data-hours")!;
        Assert.StartsWith("""[{"open":true,"opens":660,"closes":1560,"name":"Sunday"},{"open":false,"opens":600,"closes":1380,"name":"Monday"},{"open":true,"opens":570,"closes":1515,"name":"Tuesday"}""", week);

        // The form remembers the closed day's times.
        var form = await admin.Get("/site/hours");
        Assert.False(form.Html.QuerySelector("[name='Days[0].IsOpen'][type=checkbox]")!.HasAttribute("checked"));
        Assert.Equal("10:00", Value(form, "Days[0].From"));
    }

    [Fact]
    public async Task Bad_opening_hours_change_nothing_and_say_where_the_problem_is()
    {
        var admin = await site.OpenAsOwner();

        var late = await admin.Fill("/site/hours", ("Days[0].To", "10:30"), ("Days[1].From", ""), ("Days[2].From", ""), ("Days[2].To", "25:00"));
        Assert.Equal((200, "Opening hours"), (late.Code, late.Heading));
        Assert.NotEmpty(late.Errors);

        var overlap = await admin.Fill("/site/hours", ("Days[0].From", "12:00"), ("Days[0].To", "10:30"));
        Assert.Equal(["This runs into the next day. Choose an earlier time."], overlap.Errors);
        Assert.Equal("10:30", Value(overlap, "Days[0].To"));

        var missing = await admin.Fill("/site/hours", ("Days[6].From", ""));
        Assert.Equal(["Choose a time"], missing.Errors);

        Assert.Equal("Monday 10:00 AM to 11:00 PM", Rows(await site.Open().Get("/"))[0]);
        Assert.False(await site.Db(db => db.SiteParts.AnyAsync()));
    }

    [Fact]
    public async Task A_form_without_the_whole_week_or_its_words_is_refused()
    {
        var admin = await site.OpenAsOwner();

        Assert.Equal(400, (await admin.Send("/site/hours", ("Days[0].IsOpen", "true"))).Code);
        Assert.Equal(400, (await admin.Fill("/site/hours", ("Words[0].Key", "Our story"))).Code);
        Assert.Equal(400, (await admin.Send("/site", "/site/reset", ("part", "Everything"))).Code);
        Assert.Equal(400, (await admin.Send("/site", "/site/reset", ("part", "99"))).Code);
    }

    // ---- The story

    [Fact]
    public async Task The_story_can_be_rewritten_illustrated_and_hidden()
    {
        var admin = await site.OpenAsOwner();
        await admin.Fill("/site/story", Photo,
            ("Words[0].English", "How we began"), ("Words[0].Arabic", "بدأنا إزاي"),
            ("Words[1].English", "One pot.\nOne street <b>corner</b>."), ("Words[1].Arabic", "حلة واحدة."),
            ("Words[2].English", ""), ("Words[2].Arabic", ""), ("Words[3].English", "Our pot"), ("Words[3].Arabic", "الحلة بتاعتنا"));

        var page = await site.Open().Get("/");
        var story = page.Html.QuerySelector("#story")!;
        Assert.Equal(["One pot.\nOne street <b>corner</b>."], story.QuerySelectorAll("p").Select(p => p.TextContent));
        Assert.Empty(story.QuerySelectorAll("b"));
        Assert.Equal("How we began", story.QuerySelector("h2")!.TextContent);
        Assert.Equal("How we began", page.Html.QuerySelector(".site-nav a[href='/#story']")!.TextContent);
        Assert.Equal("بدأنا إزاي", (await site.Open("ar").Get("/")).Html.QuerySelector("#story h2")!.TextContent);

        var photo = story.QuerySelector("img")!;
        Assert.Matches("^/photos/[0-9a-f]{32}\\.webp$", photo.GetAttribute("src"));
        Assert.Equal("Our pot", photo.GetAttribute("alt"));
        Assert.Equal((200, 1), ((int)(await site.Open().Download(photo.GetAttribute("src")!)).StatusCode, site.CountPhotos()));

        // Saving again keeps the photo. A new one replaces it.
        await admin.Fill("/site/story");
        Assert.True(site.HasPhoto(photo.GetAttribute("src")!));
        await admin.Fill("/site/story", Photo);
        Assert.Equal((false, 1), (site.HasPhoto(photo.GetAttribute("src")!), site.CountPhotos()));

        await admin.Fill("/site/story", ("IsShown", "false"));
        page = await site.Open().Get("/");
        Assert.Null(page.Html.QuerySelector("#story"));
        Assert.Null(page.Html.QuerySelector("a[href='/#story']"));

        // Putting it back also cleans up the photo.
        Assert.Equal("/site", (await admin.Press("/site/story", "Put this part back")).Location);
        story = (await site.Open().Get("/")).Html.QuerySelector("#story")!;
        Assert.Equal(("Our story", "/img/grill.jpg", 2), (story.QuerySelector("h2")!.TextContent, story.QuerySelector("img")!.GetAttribute("src"), story.QuerySelectorAll("p").Length));
        Assert.Equal(0, site.CountPhotos());
    }

    [Fact]
    public async Task A_story_needs_its_words_in_both_languages_and_a_photo()
    {
        var admin = await site.OpenAsOwner();

        var page = await admin.Fill("/site/story", ("Words[0].Arabic", ""), ("Words[1].English", new string('x', 1001)));
        Assert.Equal(["Write something here", "Use at most 1000 characters"], page.Errors);
        Assert.Equal("input-validation-error", page.Html.QuerySelector("[name='Words[0].Arabic']")!.ClassName);

        Assert.NotEmpty((await admin.Fill("/site/story", ("Photo", ""))).Errors);
        Assert.NotEmpty((await admin.Fill("/site/story", ("Photo", "javascript:alert(1)"))).Errors);
        Assert.NotEmpty((await admin.Fill("/site/story", "not a photo"u8.ToArray())).Errors);

        // Nothing is kept from a form that failed, not even the photo that came with it.
        Assert.NotEmpty((await admin.Fill("/site/story", Photo, ("Words[0].English", ""))).Errors);
        Assert.Equal(0, site.CountPhotos());
        Assert.False(await site.Db(db => db.SiteWords.AnyAsync()));
    }

    // ---- The rest of the home page

    [Fact]
    public async Task The_welcome_can_change_completely()
    {
        var admin = await site.OpenAsOwner();
        await admin.Fill("/site/welcome", Photo, ("Words[0].English", ""), ("Words[0].Arabic", ""), ("Words[1].English", "Hungry?"), ("Words[2].English", ""), ("Words[2].Arabic", ""));

        var hero = (await site.Open().Get("/")).Html.QuerySelector(".hero")!;
        Assert.Null(hero.QuerySelector(".hero__welcome"));
        Assert.Null(hero.QuerySelector(".hero__lead"));
        Assert.Null(hero.QuerySelector(".medallion"));
        Assert.StartsWith("/photos/", hero.QuerySelector(".hero__photo img")!.GetAttribute("src"));
        Assert.Equal("Hungry?", hero.QuerySelector("h1")!.TextContent);

        // A link works too.
        await admin.Fill("/site/welcome", ("Photo", "/img/dishes/koshari.jpg"));
        Assert.Equal("/img/dishes/koshari.jpg", (await site.Open().Get("/")).Html.QuerySelector(".hero__photo img")!.GetAttribute("src"));

        await admin.Fill("/site/welcome", ("Photo", ""), ("Words[0].English", "Welcome"), ("Words[0].Arabic", "نورتونا"));
        hero = (await site.Open().Get("/")).Html.QuerySelector(".hero")!;
        Assert.NotNull(hero.QuerySelector(".medallion"));
        Assert.Equal(("Welcome", "en", "ltr"), Word(hero));
        Assert.Equal(("نورتونا", "ar", "rtl"), Word((await site.Open("ar").Get("/")).Html.QuerySelector(".hero")!));

        static (string, string?, string?) Word(IElement hero)
        {
            var word = hero.QuerySelector(".hero__welcome")!;
            return (word.TextContent, word.GetAttribute("lang"), word.GetAttribute("dir"));
        }
    }

    [Fact]
    public async Task The_admin_decides_how_many_dishes_show()
    {
        var admin = await site.OpenAsOwner();
        Assert.Equal(3, await Shown());

        await admin.Fill("/site/dishes", ("Count", "5"));
        Assert.Equal(5, await Shown());
        Assert.Equal(5, (await admin.Get("/staff")).Html.QuerySelectorAll(".menu-row").Length);

        Assert.Equal(["Enter a number from 1 to 12"], (await admin.Fill("/site/dishes", ("Count", "13"))).Errors);
        Assert.Equal(["Enter a number"], (await admin.Fill("/site/dishes", ("Count", ""))).Errors);
        Assert.Equal(5, await Shown());

        await admin.Fill("/site/dishes", ("IsShown", "false"));
        Assert.Equal(0, await Shown());
        Assert.DoesNotContain("Guests see these", (await admin.Get("/staff")).Text);

        async Task<int> Shown() => (await site.Open().Get("/")).Html.QuerySelectorAll(".top-dish").Length;
    }

    [Fact]
    public async Task Phones_address_and_map_can_change()
    {
        var admin = await site.OpenAsOwner();
        await admin.Fill("/site/visit", ("Phones[0]", "19019"), ("Phones[1]", ""), ("Phones[3]", " 010 1234 5678 "), ("MapLink", "https://maps.app.goo.gl/x?a=1&b=2"),
            ("Words[2].English", "7 Nile St"), ("Words[3].English", ""), ("Words[3].Arabic", ""));

        var page = await site.Open().Get("/");
        Assert.Equal(["tel:19019 19019", "tel:+201012345678 010 1234 5678"], page.Html.QuerySelectorAll(".phones a").Select(a => $"{a.GetAttribute("href")} {a.TextContent}"));
        Assert.Equal("tel:19019", page.Html.QuerySelector(".hero a[href^=tel]")!.GetAttribute("href"));
        Assert.Equal("7 Nile St", page.Html.QuerySelector("address")!.TextContent.Trim());
        Assert.NotNull(page.Html.QuerySelector("a[href='https://maps.app.goo.gl/x?a=1&b=2']"));

        Assert.Equal(["Enter a phone number, for example 0237022421 or 19019"], (await admin.Fill("/site/visit", ("Phones[1]", "call me"))).Errors);
        Assert.Equal(["Enter a link that starts with https://"], (await admin.Fill("/site/visit", ("MapLink", "javascript:alert(1)"))).Errors);
        Assert.Equal(["Use at most 4 numbers"], (await admin.Fill("/site/visit", ("Phones[1]", "19020"), ("Phones[2]", "19021"), ("Phones[3]", "19022"), ("Phones[4]", "19023"))).Errors);

        await admin.Fill("/site/visit", ("Phones[0]", ""), ("Phones[1]", ""), ("MapLink", ""));
        page = await site.Open().Get("/");
        Assert.Empty(page.Html.QuerySelectorAll("a[href^=tel], a[href*='goo.gl']"));

        await admin.Fill("/site/visit", ("IsShown", "false"));
        page = await site.Open().Get("/");
        Assert.Empty(page.Html.QuerySelectorAll("#visit, a[href='/#visit']"));
        Assert.NotNull(page.Html.QuerySelector("[data-hours]"));
    }

    [Fact]
    public async Task Only_admins_see_the_edit_links_on_the_home_page()
    {
        Assert.Equal(["/site/welcome", "/site/dishes", "/site/story", "/site/hours", "/site/visit"], await Links(await site.OpenAsOwner()));
        Assert.Empty(await Links(site.Open()));
        Assert.Empty(await Links(await site.OpenAsCustomer()));
        Assert.Empty(await Links(await site.OpenAsWaiter()));

        static async Task<string[]> Links(Browser browser) => [.. (await browser.Get("/")).Html.QuerySelectorAll("main a[href^='/site']").Select(a => a.GetAttribute("href")!)];
    }

    // ---- Name, logo and colors

    [Fact]
    public void The_style_sheet_starts_in_the_first_colors()
    {
        // The site only writes the colors that differ from the first ones, so the style sheet has to hold those.
        var file = site.Services.GetRequiredService<IWebHostEnvironment>().WebRootFileProvider.GetFileInfo("css/site.css");
        using var reader = new StreamReader(file.CreateReadStream());
        var css = reader.ReadToEnd();
        var first = Palette.Default;

        Assert.Equal((first.Main, first.Accent, first.Second, first.Soft, first.Ink), (Color("main"), Color("bright"), Color("second"), Color("soft"), Color("ink")));

        string Color(string name) => Regex.Match(css, $@"--{name}:\s*(#[0-9a-f]{{6}});").Groups[1].Value;
    }

    [Fact]
    public async Task The_medallion_takes_its_colors_from_the_site_but_for_its_green_leaves()
    {
        var page = await site.Open().Get("/");
        var colors = page.Html.QuerySelectorAll(".medallion [fill], .medallion [stroke]")
            .SelectMany(e => new[] { e.GetAttribute("fill"), e.GetAttribute("stroke") })
            .Where(c => c?.StartsWith('#') == true)
            .Distinct();

        Assert.Equal(["#2e8b57"], colors);
    }

    [Fact]
    public async Task The_name_logo_colors_and_letters_change_on_every_page()
    {
        var admin = await site.OpenAsOwner();
        Assert.Null((await site.Open().Get("/")).Html.QuerySelector("style"));

        var saved = await admin.Fill("/site/look", Photo, ("Words[0].English", "Cairo Kitchen"), ("Words[0].Arabic", "مطبخ القاهرة"), ("Words[3].English", "EGP {0}"),
            ("Main", "#1B4D2B"), ("TitleFont", "Lalezar"), ("TextFont", "Cairo"));
        Assert.Equal("/site", saved.Location);

        var page = await site.Open().Get("/menu");
        Assert.Equal("Cairo Kitchen", page.Html.QuerySelector(".wordmark")!.TextContent.Trim());
        Assert.Equal("Menu | Cairo Kitchen", page.Html.Title);
        Assert.Contains("EGP ", page.Html.QuerySelector(".price")!.TextContent);
        Assert.Equal("مطبخ القاهرة", (await site.Open("ar").Get("/menu")).Html.QuerySelector(".wordmark")!.TextContent.Trim());

        var logo = page.Html.QuerySelector(".wordmark img")!.GetAttribute("src")!;
        Assert.StartsWith("/photos/", logo);
        Assert.Equal(logo, page.Html.QuerySelector("link[rel=icon]")!.GetAttribute("href"));
        Assert.Equal(logo, page.Html.QuerySelector(".site-footer img")!.GetAttribute("src"));
        Assert.Equal("#1b4d2b", page.Html.QuerySelector("meta[name=theme-color]")!.GetAttribute("content"));
        Assert.Equal("/fonts/lalezar/lalezar-latin.woff2", page.Html.QuerySelector("link[rel=preload]")!.GetAttribute("href"));
        Assert.Equal(200, (int)(await site.Open().Download("/fonts/lalezar/lalezar-latin.woff2")).StatusCode);
        var style = page.Html.QuerySelector("style")!.TextContent;
        Assert.Contains("--main:#1b4d2b;", style);
        Assert.Contains("--display:\"Lalezar\"", style);
        Assert.Contains("--body:\"Cairo\"", style);

        var border = await site.Open().Download("/theme/border.svg");
        Assert.Equal("image/svg+xml", border.Content.Headers.ContentType!.MediaType);
        Assert.Equal(404, (int)(await site.Open().Download("/theme/appsettings.svg")).StatusCode);

        // Without a logo of its own, the drawn one takes the new colors.
        await admin.Fill("/site/look", ("Photo", ""));
        page = await site.Open().Get("/");
        Assert.StartsWith("/theme/mark.svg?v=1b4d2b", page.Html.QuerySelector(".wordmark img")!.GetAttribute("src"));
        Assert.Contains("#1b4d2b", await (await site.Open().Download("/theme/mark.svg")).Content.ReadAsStringAsync());
        Assert.Equal(0, site.CountPhotos());

        var email = await PasswordEmail();
        Assert.Equal(("Cairo Kitchen", "Reset your Cairo Kitchen password"), (email.FromName, email.Subject));
    }

    [Fact]
    public async Task English_pages_can_have_letters_of_their_own()
    {
        var admin = await site.OpenAsOwner();
        var form = (await admin.Get("/site/look")).Html;
        Assert.Equal(["", .. LookPart.EnglishTitleFonts], form.QuerySelectorAll("select[name=EnglishTitleFont] option").Select(o => o.GetAttribute("value")));
        Assert.Equal(["", .. LookPart.EnglishTextFonts], form.QuerySelectorAll("select[name=EnglishTextFont] option").Select(o => o.GetAttribute("value")));
        Assert.Equal("", Picked(form, "EnglishTitleFont"));

        await admin.Fill("/site/look", ("EnglishTitleFont", "Fraunces"), ("EnglishTextFont", "Lora"));
        Assert.Equal(("Fraunces", "Lora", "Rakkas"), Picks((await admin.Get("/site/look")).Html));

        var english = (await site.Open().Get("/menu")).Html;
        var style = english.QuerySelector("style")!.TextContent;
        Assert.Contains("--display:\"Fraunces\",\"Rakkas\",Georgia,serif;--display-weight:600;", style);
        Assert.Contains("--body:\"Lora\",\"Mada\",\"Segoe UI\",sans-serif;", style);
        Assert.Equal("/fonts/fraunces/fraunces-latin.woff2", english.QuerySelector("link[rel=preload]")!.GetAttribute("href"));
        foreach (var file in new[] { "/fonts/fraunces/fraunces-latin.woff2", "/fonts/lora/lora-latin.woff2" })
        {
            Assert.Equal(200, (int)(await site.Open().Download(file)).StatusCode);
        }

        // The Arabic pages keep their own.
        var arabic = (await site.Open("ar").Get("/menu")).Html;
        Assert.Null(arabic.QuerySelector("style"));
        Assert.Equal("/fonts/rakkas/rakkas-arabic.woff2", arabic.QuerySelector("link[rel=preload]")!.GetAttribute("href"));

        foreach (var field in new[] { "EnglishTitleFont", "EnglishTextFont" })
        {
            Assert.Equal(["Choose one from the list"], (await admin.Fill("/site/look", (field, "Comic Sans"))).Errors);
        }

        await admin.Fill("/site/look", ("EnglishTitleFont", ""), ("EnglishTextFont", ""));
        Assert.Null((await site.Open().Get("/menu")).Html.QuerySelector("style"));
        Assert.Equal(("", "", "Rakkas"), Picks((await admin.Get("/site/look")).Html));

        static (string?, string?, string?) Picks(IDocument html) => (Picked(html, "EnglishTitleFont"), Picked(html, "EnglishTextFont"), Picked(html, "TitleFont"));
    }

    [Fact]
    public async Task Colors_nobody_can_read_are_refused()
    {
        var admin = await site.OpenAsOwner();

        var page = await admin.Fill("/site/look", ("Main", "#ffeeee"), ("Ink", "#999999"));
        Assert.Equal(2, page.Errors.Length);
        Assert.All(page.Errors, e => Assert.Equal("This is too light to read. Choose a darker one.", e));
        Assert.Equal("#ffeeee", Value(page, "Main"));

        Assert.Equal(["Choose a color"], (await admin.Fill("/site/look", ("Accent", "red;}</style><script>"))).Errors);
        Assert.Equal(["Choose one from the list"], (await admin.Fill("/site/look", ("TitleFont", "Comic Sans"))).Errors);
        Assert.Null((await site.Open().Get("/")).Html.QuerySelector("style"));
    }

    // ---- The bottom of the pages, and emails

    [Fact]
    public async Task The_bottom_of_the_pages_can_change()
    {
        var admin = await site.OpenAsOwner();

        // Saving it as it is keeps the list the site came with.
        await admin.Fill("/site/footer");
        Assert.False(await site.Db(db => db.SiteParts.AnyAsync()));
        Assert.Contains("https://", (await site.Open().Get("/credits")).Text);

        await admin.Fill("/site/footer", ("DesignerLink", ""), ("Words[1].English", "Made in Cairo"), ("Credits", "Grill by Ali <i>x</i>\nhttps://example.test/a?b=1"));
        var page = await site.Open().Get("/");
        Assert.Equal(["Photo credits", "Made in Cairo"], page.Html.QuerySelectorAll(".site-footer li").Select(li => li.TextContent.Trim()));
        Assert.Equal("/credits", Assert.Single(page.Html.QuerySelectorAll(".site-footer a")).GetAttribute("href"));
        var credits = (await site.Open().Get("/credits")).Html.QuerySelector(".credits")!;
        Assert.Equal("https://example.test/a?b=1", Assert.Single(credits.QuerySelectorAll("a")).GetAttribute("href"));
        Assert.Contains("Grill by Ali <i>x</i>", credits.TextContent);

        await admin.Fill("/site/footer", ("Credits", ""), ("Words[1].English", ""), ("Words[1].Arabic", ""));
        Assert.Empty((await site.Open().Get("/")).Html.QuerySelectorAll(".site-footer li"));
        Assert.Equal(404, (await site.Open().Get("/credits")).Code);

        Assert.NotEmpty((await admin.Fill("/site/footer", ("DesignerLink", "javascript:x"))).Errors);
    }

    [Fact]
    public async Task The_password_email_uses_the_admins_words()
    {
        var admin = await site.OpenAsOwner();
        await admin.Fill("/site/emails", ("Words[0].English", "{0}: new password"), ("Words[1].English", "Dear {0}!"), ("Words[4].English", ""), ("Words[4].Arabic", ""));

        var email = await PasswordEmail();
        var text = new HtmlParser().ParseDocument(email.Html).Body!.TextContent;
        Assert.Equal("Nile & Spice: new password", email.Subject);
        Assert.Contains("Dear Nour!", text);
        Assert.DoesNotContain("ignore this email", text);
        Assert.Equal(["Keep the parts in curly brackets, such as {0}, and add no others"], (await admin.Fill("/site/emails", ("Words[1].English", "Dear guest"))).Errors);
    }

    // ---- Any word

    [Fact]
    public async Task Any_word_can_be_found_changed_and_put_back()
    {
        var admin = await site.OpenAsOwner();
        var list = await admin.Get("/site/words?q=Skip+to+content");
        var link = Assert.Single(list.Html.QuerySelectorAll(".log--words tbody a")).GetAttribute("href")!;

        Assert.Equal("/site/words", (await admin.Fill(link, ("English", "Jump <to> the food"), ("Arabic", "على الأكل"))).Location);
        Assert.Equal("Jump <to> the food", (await site.Open().Get("/")).Html.QuerySelector(".skip-link")!.TextContent);
        Assert.Equal("على الأكل", (await site.Open("ar").Get("/")).Html.QuerySelector(".skip-link")!.TextContent);
        Assert.Single((await admin.Get("/site/words?changed=true")).Html.QuerySelectorAll(".log tbody tr"));

        Assert.Equal("/site/words", (await admin.Press(link, "Put the first text back")).Location);
        Assert.Equal("Skip to content", (await site.Open().Get("/")).Html.QuerySelector(".skip-link")!.TextContent);
        Assert.Contains("Nothing matches", (await admin.Get("/site/words?changed=true")).Text);
        Assert.Equal(404, (await admin.Get("/site/words/edit?area=Page&key=nothing")).Code);
    }

    [Fact]
    public async Task Messages_and_counts_are_words_too()
    {
        var admin = await site.OpenAsOwner();
        await admin.Fill("/site/words/edit?area=Message&key=account.sign-in.failed", ("English", "No such guest."));
        await admin.Fill("/site/words/edit?area=Count&key=dish.other", ("English", "{0} plates"));
        await admin.Fill("/site/words/edit?area=Page&key=Enter%20your%20name", ("English", "Who are you?"));

        Assert.Equal(["No such guest."], (await site.Open().SignIn(Site.Owner, "wrong-password")).Errors);
        Assert.Matches(@"\d+ plates", (await admin.Get("/staff")).Text);
        Assert.Contains("Who are you?", (await site.Open().Send("/account/register", ("FullName", ""), ("Email", "a@b.test"))).Errors);

        foreach (var (area, key) in new[] { ("Message", "account.sign-in.failed"), ("Count", "dish.other"), ("Page", "Enter your name") })
        {
            await admin.Send("/site/words", "/site/words/reset", ("area", area), ("key", key));
        }
    }

    // ---- Keeping it

    [Fact]
    public async Task Everything_is_still_there_after_a_restart()
    {
        var admin = await site.OpenAsOwner();
        await admin.Fill("/site/hours", ("Days[0].IsOpen", "false"));
        await admin.Fill("/site/story", ("Words[0].English", "How we began"), ("Photo", "/img/dishes/koshari.jpg"));
        await admin.Fill("/site/look", ("Main", "#1b4d2b"), ("TitleFont", "Cairo"));
        await admin.Fill("/site/visit", ("Phones[0]", "19019"));
        await admin.Fill("/site/dishes", ("Count", "4"));

        await using var restarted = site.WithWebHostBuilder(_ => { });
        var client = restarted.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        var page = await new Browser(client, "en").Get("/");

        Assert.Equal("Monday Closed", Rows(page)[0]);
        Assert.Equal("How we began", page.Html.QuerySelector("#story h2")!.TextContent);
        Assert.Equal("/img/dishes/koshari.jpg", page.Html.QuerySelector("#story img")!.GetAttribute("src"));
        Assert.Contains("--main:#1b4d2b", page.Html.QuerySelector("style")!.TextContent);
        Assert.Equal("tel:19019", page.Html.QuerySelector(".phones a")!.GetAttribute("href"));
        Assert.Equal(4, page.Html.QuerySelectorAll(".top-dish").Length);
    }

    [Fact]
    public async Task A_damaged_part_shows_the_way_it_came_and_the_rest_still_works()
    {
        var admin = await site.OpenAsOwner();
        await admin.Fill("/site/hours", ("Days[0].IsOpen", "false"));
        await admin.Fill("/site/dishes", ("Count", "4"));
        Assert.Equal(1, await site.Db(db => db.SiteParts.Where(p => p.Part == SitePart.Hours).ExecuteUpdateAsync(s => s.SetProperty(p => p.Json, "{not json"))));

        await using var restarted = site.WithWebHostBuilder(_ => { });
        var client = restarted.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        var page = await new Browser(client, "en").Get("/");

        Assert.Equal("Monday 10:00 AM to 11:00 PM", Rows(page)[0]);
        Assert.Equal(4, page.Html.QuerySelectorAll(".top-dish").Length);
    }

    [Fact]
    public async Task Two_admins_saving_at_once_both_keep_their_changes()
    {
        var (first, second) = (await site.OpenAsOwner(), await site.OpenAsOwner());

        await Task.WhenAll(
            first.Fill("/site/hours", ("Days[0].IsOpen", "false")),
            second.Fill("/site/dishes", ("Count", "7")),
            first.Fill("/site/emails", ("Words[3].English", "Go")),
            second.Fill("/site/story", ("Words[0].English", "How we began")));

        var page = await site.Open().Get("/");
        Assert.Equal(("Monday Closed", "How we began"), (Rows(page)[0], page.Html.QuerySelector("#story h2")!.TextContent));
        Assert.Equal(["Dishes", "Hours"], (await site.Db(db => db.SiteParts.Select(p => p.Part).ToListAsync())).Select(p => p.ToString()).Order());
        Assert.Equal(2, await site.Db(db => db.SiteWords.CountAsync()));
    }

    [Fact]
    public async Task The_history_says_who_changed_what()
    {
        var admin = await site.OpenAsOwner();
        foreach (var part in new[] { "welcome", "dishes", "story", "visit", "hours", "look", "footer", "emails" }) await admin.Fill($"/site/{part}");

        var page = await admin.Get("/dashboard/activity?what=site&days=1");
        Assert.Equal(
            ["Editing words", "Editing the bottom of the pages", "Editing the name and look", "Editing the opening hours",
             "Editing the address and phones", "Editing the story", "Editing the dishes on the home page", "Editing the welcome"],
            page.Html.QuerySelectorAll(".log tbody tr").Take(8).Select(row => row.QuerySelectorAll("td")[2].TextContent.Trim().Split('\n')[0].Trim()));
        Assert.Contains(Site.Owner, page.Text);
    }

    [Fact]
    public async Task The_owner_edits_each_booking_email_in_both_languages()
    {
        var admin = await site.OpenAsOwner();
        Assert.NotNull((await admin.Get("/site")).Html.QuerySelector("main a[href='/site/booking-emails']"));
        Assert.Equal(
            ["booked", "reminder", "cancelled", "restaurant-cancelled", "nobody-came"],
            (await admin.Get("/site/booking-emails")).Html.QuerySelectorAll("main a[href^='/site/booking-emails/']")
                .Select(a => a.GetAttribute("href")!["/site/booking-emails/".Length..]));

        await admin.Fill("/site/booking-emails/booked", ("Words[0].English", "{0}: your table is booked"), ("Words[0].Arabic", "{0}: الترابيزة اتحجزت"));
        await admin.Fill("/site/booking-emails/reminder", ("Words[0].English", "{0} tonight"));
        Assert.Equal("Nile & Spice: your table is booked", (await BookingEmail(BookingEmailKind.Confirmation, Language.English)).Subject);
        Assert.Equal("نايل آند سبايس: الترابيزة اتحجزت", (await BookingEmail(BookingEmailKind.Confirmation, Language.Arabic)).Subject);

        await admin.Send("/site/booking-emails/booked", "/site/reset", ("part", nameof(SitePart.BookedEmail)));
        Assert.Equal("Your booking at Nile & Spice is confirmed", (await BookingEmail(BookingEmailKind.Confirmation, Language.English)).Subject);
        Assert.Equal("Nile & Spice tonight", (await BookingEmail(BookingEmailKind.Reminder, Language.English)).Subject);
    }

    [Fact]
    public async Task An_emptied_line_leaves_no_gap_in_the_email()
    {
        var admin = await site.OpenAsOwner();
        await admin.Fill("/site/booking-emails/booked", ("Words[4].English", ""), ("Words[5].English", ""));

        var page = new HtmlParser().ParseDocument((await BookingEmail(BookingEmailKind.Confirmation, Language.English)).Html);

        Assert.DoesNotContain("The ticket is there to download.", page.Body!.TextContent);
        Assert.DoesNotContain("because you booked", page.Body.TextContent);
        Assert.DoesNotContain(page.Body.QuerySelectorAll("p, div"), e => e.Children.Length == 0 && e.TextContent.Trim().Length == 0);
    }

    [Fact]
    public async Task An_unknown_booking_email_is_not_found()
    {
        var admin = await site.OpenAsOwner();
        Assert.Equal(404, (await admin.Get("/site/booking-emails/invoice")).Code);
        Assert.Equal(404, (await admin.Send("/site/booking-emails", "/site/booking-emails/invoice", ("Words[0].Key", "Booking number"))).Code);
    }

    private async Task<EmailMessage> BookingEmail(BookingEmailKind kind, Language language)
    {
        var start = new DateTimeOffset(2026, 12, 18, 17, 0, 0, TimeSpan.Zero);
        var booking = new BookingDto("K7M3QX9P", start, start.AddHours(2), 2, null, [new PlaceDto(1, PlaceKind.Table, 6, 6, 0, 0)], start.AddDays(-1), null, null,
            Guid.NewGuid(), "Sara", null);
        await using var scope = site.Services.CreateAsyncScope();
        return scope.ServiceProvider.GetRequiredService<IEmailWriter>().Booking(kind, booking, language, "Sara", "sara@example.com");
    }

    private async Task<EmailMessage> PasswordEmail()
    {
        await using var scope = site.Services.CreateAsyncScope();
        return scope.ServiceProvider.GetRequiredService<IEmailWriter>().PasswordReset("Nour", "nour@example.com", "https://nilespice.test/x", Language.English);
    }

    private static string? Value(Page page, string name) => page.Html.QuerySelector($"[name='{name}']:not([type=checkbox])")!.GetAttribute("value");

    private static string? Picked(IDocument html, string name) => html.QuerySelector($"select[name='{name}'] option[selected]")?.GetAttribute("value");

    private static string[] Rows(Page page) =>
        [.. page.Html.QuerySelectorAll(".hours tr").Select(row => string.Join(' ', row.Children.Select(cell => cell.TextContent.Trim())))];

    internal static byte[] Draw()
    {
        using var bitmap = new SKBitmap(300, 200);
        bitmap.Erase(SKColors.OrangeRed);
        using var data = bitmap.Encode(SKEncodedImageFormat.Jpeg, 90);
        return data.ToArray();
    }
}
