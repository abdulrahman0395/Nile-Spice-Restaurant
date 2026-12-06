using Microsoft.EntityFrameworkCore;
using NileSpice.Domain.Activities;
using SkiaSharp;

namespace NileSpice.IntegrationTests;

[Collection("site")]
public class PhotoTests(Site site)
{
    private const string NotAPhoto = "This file isn't a photo we can open. Use a JPG, PNG or WebP photo.";
    private static readonly byte[] Photo = Draw();

    private static (string, string)[] Dish(string name, string photo = "", string course = "2") =>
        [("NameEn", name), ("IngredientsEn", "x"), ("Price", "45"), ("CourseId", course), ("Photo", photo)];

    [Fact]
    public async Task A_dish_photo_is_kept_shown_and_cleaned_up()
    {
        var before = site.CountPhotos();
        var admin = await site.OpenAsOwner();

        // The upload wins when there is also a link.
        Assert.Equal("/menu", (await admin.SendPhoto("/menu/add", Photo, Dish("Shot", "/img/a.jpg"))).Location);
        var (id, first) = await DishPhoto();
        Assert.Matches("^/photos/[0-9a-f]{32}\\.webp$", first);
        Assert.Equal(first, (await site.Open().Get("/menu")).Html.QuerySelector($"#dish-{id} img")!.GetAttribute("src"));

        var download = await site.Open().Download(first);
        Assert.Equal((200, "image/webp"), ((int)download.StatusCode, download.Content.Headers.ContentType!.MediaType));
        Assert.Equal("nosniff", download.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Contains("immutable", download.Headers.CacheControl!.ToString());
        using (var bitmap = SKBitmap.Decode(await download.Content.ReadAsByteArrayAsync())) Assert.Equal((1200, 600), (bitmap.Width, bitmap.Height));

        // Saving again without a new photo keeps this one.
        var form = await admin.Get($"/menu/{id}/edit");
        Assert.Equal(first, form.Html.QuerySelector("input[name=Photo]")!.GetAttribute("value"));
        Assert.False(form.Html.QuerySelector("details")!.HasAttribute("open"));
        await admin.SendPhoto($"/menu/{id}/edit", null, Dish("Shot", first));
        Assert.Equal((id, first), await DishPhoto());
        Assert.True(site.HasPhoto(first));

        // A new photo replaces it.
        await admin.SendPhoto($"/menu/{id}/edit", Photo, Dish("Shot", first));
        var second = (await DishPhoto()).Photo;
        Assert.NotEqual(first, second);
        Assert.Equal((false, true), (site.HasPhoto(first), site.HasPhoto(second)));
        Assert.Equal(404, (int)(await site.Open().Download(first)).StatusCode);

        // So does a link.
        await admin.Send($"/menu/{id}/edit", Dish("Shot", "/img/a.jpg"));
        Assert.False(site.HasPhoto(second));

        // Deleting the dish deletes its photo.
        await admin.SendPhoto($"/menu/{id}/edit", Photo, Dish("Shot"));
        Assert.Equal(before + 1, site.CountPhotos());
        await admin.Press("/menu", "Delete Shot");
        Assert.Equal(before, site.CountPhotos());

        Task<(int Id, string Photo)> DishPhoto() => site.Db(async db =>
        {
            var dish = await db.Dishes.SingleAsync(d => d.Name.English == "Shot");
            return (dish.Id, dish.Photo);
        });
    }

    [Fact]
    public async Task A_dish_can_lose_its_photo_and_get_one_again()
    {
        var before = site.CountPhotos();
        var admin = await site.OpenAsOwner();

        // Pressing the plate chooses a photo, like the one on the profile.
        var empty = (await admin.Get("/menu/add")).Html.QuerySelector("[data-photo-field=optional]")!;
        Assert.NotNull(empty.QuerySelector("label[for=PhotoFile] .plate"));
        Assert.Null(empty.QuerySelector("img"));
        Assert.Equal("Add a photo", empty.QuerySelector("[data-photo-text]")!.TextContent);

        Assert.Equal("/menu", (await admin.SendPhoto("/menu/add", Photo, Dish("Bare"))).Location);
        var dish = await site.Db(db => db.Dishes.SingleAsync(d => d.Name.English == "Bare"));
        var full = (await admin.Get($"/menu/{dish.Id}/edit")).Html.QuerySelector("[data-photo-field=optional]")!;
        Assert.Equal(dish.Photo, full.QuerySelector("label[for=PhotoFile] img")!.GetAttribute("src"));
        Assert.Equal("Change photo", full.QuerySelector("[data-photo-text]")!.TextContent);

        // Removing it empties the box, so the form comes without a photo.
        Assert.Equal("/menu", (await admin.SendPhoto($"/menu/{dish.Id}/edit", null, Dish("Bare", " "))).Location);
        Assert.Equal("", await site.Db(db => db.Dishes.Where(d => d.Id == dish.Id).Select(d => d.Photo).SingleAsync()));
        Assert.False(site.HasPhoto(dish.Photo));
        var row = (await site.Open().Get("/menu")).Html.QuerySelector($"#dish-{dish.Id}")!;
        Assert.NotNull(row.QuerySelector(".plate"));
        Assert.Null(row.QuerySelector("img"));

        await admin.SendPhoto($"/menu/{dish.Id}/edit", Photo, Dish("Bare"));
        Assert.Equal(before + 1, site.CountPhotos());
        await admin.Press("/menu", "Delete Bare");
        Assert.Equal(before, site.CountPhotos());
    }

    [Theory]
    [InlineData("", NotAPhoto)]
    [InlineData("<script>alert(1)</script>", NotAPhoto)]
    [InlineData("<svg xmlns='http://www.w3.org/2000/svg'><script>alert(1)</script></svg>", NotAPhoto)]
    [InlineData("11 MB", "This photo is bigger than 10 MB. Choose a smaller one.")]
    public async Task Files_that_are_not_good_photos_are_refused_everywhere(string content, string problem)
    {
        var file = content == "11 MB" ? new byte[11 * 1024 * 1024] : System.Text.Encoding.UTF8.GetBytes(content);
        var before = site.CountPhotos();
        var email = NewEmail();
        var admin = await site.OpenAsOwner();

        Assert.Equal([problem], (await admin.SendPhoto("/menu/add", file, Dish("Bad photo", "/img/a.jpg"))).Errors);
        Assert.Equal([problem], (await admin.SendPhoto("/menu/1/edit", file, Dish("Bad photo", "/img/a.jpg"))).Errors);
        Assert.Equal([problem], (await admin.SendPhoto("/team/add", file, [.. Person(email), .. Password])).Errors);
        Assert.Equal([problem], (await admin.SendPhoto(await site.Link("/team/{manager}/edit"), file, Person(email))).Errors);
        Assert.Equal([problem], (await site.Open().SendPhoto("/account/register", file, [.. Person(email), .. Password])).Errors);
        Assert.Equal([problem], (await (await site.OpenAsCustomer()).SendOwnPhoto(file)).Errors);

        Assert.False(await site.Db(db => db.Dishes.AnyAsync(d => d.Name.English == "Bad photo")));
        Assert.False(await site.Db(db => db.Users.AnyAsync(u => u.Email == email)));
        Assert.Equal(before, site.CountPhotos());
    }

    [Fact]
    public async Task The_message_is_in_Arabic_for_Arabic_visitors() =>
        Assert.Equal(["الملف ده مش صورة نعرف نفتحها. استخدم صورة JPG أو PNG أو WebP."],
            (await site.Open("ar").SendPhoto("/account/register", [1, 2, 3], [.. Person(NewEmail()), .. Password])).Errors);

    [Fact]
    public async Task No_file_is_left_behind_when_the_form_fails()
    {
        var before = site.CountPhotos();
        var admin = await site.OpenAsOwner();

        Assert.Equal(["Choose a course"], (await admin.SendPhoto("/menu/add", Photo, Dish("Bad", course: "99"))).Errors);
        Assert.Equal(["Choose a course"], (await admin.SendPhoto("/menu/1/edit", Photo, Dish("Bad", course: "99"))).Errors);
        Assert.Equal(["This email already has an account"], (await site.Open().SendPhoto("/account/register", Photo, [.. Person(Site.Owner), .. Password])).Errors);
        Assert.Equal(["This email already has an account"], (await admin.SendPhoto("/team/add", Photo, [.. Person(Site.Owner), .. Password])).Errors);
        Assert.Equal(["This email already has an account"], (await admin.SendPhoto(await site.Link("/team/{manager}/edit"), Photo, Person(Site.Owner))).Errors);

        Assert.Equal(before, site.CountPhotos());
    }

    [Fact]
    public async Task Dishes_and_people_do_not_need_a_photo()
    {
        Assert.Equal("/menu", (await (await site.OpenAsOwner()).SendPhoto("/menu/add", null, Dish("Plain"))).Location);
        Assert.Equal(1, await site.RemoveDish("Plain"));

        var email = NewEmail();
        Assert.NotNull((await site.Open().SendPhoto("/account/register", null, [.. Person(email), .. Password])).Location);
        Assert.Null(await PhotoOf(email));
    }

    [Fact]
    public async Task People_set_change_and_remove_their_own_photo()
    {
        var before = site.CountPhotos();
        var email = NewEmail();
        var browser = site.Open();
        await browser.SendPhoto("/account/register", Photo, [.. Person(email), .. Password]);
        var first = await PhotoOf(email);
        Assert.Equal(first, await InTopBar());

        // The new photo shows straight away.
        Assert.Equal("/account/profile", (await browser.SendOwnPhoto(Photo)).Location);
        Assert.Contains("Your photo is saved.", (await browser.Get("/account/profile")).Text);
        var second = await PhotoOf(email);
        Assert.NotEqual(first, second);
        Assert.Equal(second, await InTopBar());
        Assert.Equal((false, true), (site.HasPhoto(first!), site.HasPhoto(second!)));

        // Saving a mobile number leaves the photo alone.
        await browser.Send("/account/phone", ("Phone", Site.NewPhone()));
        Assert.Equal(second, await PhotoOf(email));

        // Sending nothing doesn't delete it.
        Assert.Equal(["Choose a photo"], (await browser.SendOwnPhoto(null)).Errors);
        Assert.Equal(second, await PhotoOf(email));

        Assert.Equal("/account/profile", (await browser.Press("/account/profile", "Delete photo")).Location);
        Assert.Null(await PhotoOf(email));
        Assert.Null(await InTopBar());
        Assert.Equal(before, site.CountPhotos());
        Assert.DoesNotContain("Delete photo", (await browser.Get("/account/profile")).Text);

        async Task<string?> InTopBar() => (await browser.Get("/")).Html.QuerySelector(".account-link img")?.GetAttribute("src");
    }

    [Fact]
    public async Task Employee_photos_are_kept_and_cleaned_up()
    {
        var before = site.CountPhotos();
        var email = NewEmail();
        var admin = await site.OpenAsOwner();

        Assert.Equal("/team", (await admin.SendPhoto("/team/add", Photo, [.. Person(email), .. Password])).Location);
        var first = await PhotoOf(email);
        var id = await site.Db(db => db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync());
        Assert.True(site.HasPhoto(first!));

        Assert.Equal("/team", (await admin.SendPhoto($"/team/{id}/edit", Photo, [.. Person(email), ("Photo", first!)])).Location);
        Assert.Equal((false, true), (site.HasPhoto(first!), site.HasPhoto((await PhotoOf(email))!)));

        // An empty link means no photo.
        Assert.Equal("/team", (await admin.SendPhoto($"/team/{id}/edit", null, [.. Person(email), ("Photo", "")])).Location);
        Assert.Null(await PhotoOf(email));
        Assert.Equal(before, site.CountPhotos());

        await admin.SendPhoto($"/team/{id}/edit", Photo, Person(email));
        await admin.Press("/team", "Delete Photo Person");
        Assert.Equal(before, site.CountPhotos());
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("https://lh3.googleusercontent.com/a/picture=s96-c", false)]
    [InlineData("https://example.test/me.jpg", true)]
    [InlineData("https://notgoogleusercontent.com/me.jpg", true)]
    [InlineData("/photos/00000000000000000000000000000000.webp", true)]
    public async Task The_delete_button_is_only_there_for_a_photo_the_person_put(string? photo, bool shown)
    {
        var email = NewEmail();
        var browser = site.Open();
        await browser.Register(email);
        await site.Db(db => db.Users.Where(u => u.Email == email).ExecuteUpdateAsync(set => set.SetProperty(u => u.Photo, photo)));

        var page = await browser.Get("/account/profile");
        Assert.Equal(shown, page.Text.Contains("Delete photo"));
        Assert.Contains(photo is null ? "Add a photo" : "Change photo", page.Text);

        await browser.SendOwnPhoto(Photo);
        await browser.Press("/account/profile", "Delete photo");
        Assert.DoesNotContain("Delete photo", (await browser.Get("/account/profile")).Text);
    }

    [Fact]
    public async Task An_admin_can_also_use_a_link()
    {
        var admin = await site.OpenAsOwner();
        Assert.NotNull((await admin.Get("/account/profile")).Html.QuerySelector("form[action='/account/photo/link'] input[name=Photo]"));
        foreach (var other in new[] { await site.OpenAsCustomer(), await site.OpenAsWaiter() })
        {
            var profile = (await other.Get("/account/profile")).Html;
            Assert.NotNull(profile.QuerySelector("form[action='/account/photo'] input[name=PhotoFile]"));
            Assert.Empty(profile.QuerySelectorAll("input[name=Photo]"));
            Assert.DoesNotContain("link instead", profile.Body!.TextContent);
        }

        Assert.StartsWith("Enter a web address", Assert.Single((await UseLink("javascript:alert(1)")).Errors));
        Assert.Equal(["Add a photo"], (await UseLink("")).Errors);
        Assert.Null(await PhotoOf(Site.Owner));

        Assert.Equal("/account/profile", (await UseLink("/img/dishes/koshari.jpg")).Location);
        Assert.Equal("/img/dishes/koshari.jpg", await PhotoOf(Site.Owner));

        // Uploading replaces the link, and a link replaces the upload.
        await admin.SendOwnPhoto(Photo);
        var uploaded = (await PhotoOf(Site.Owner))!;
        Assert.True(site.HasPhoto(uploaded));
        await UseLink("/img/dishes/koshari.jpg");
        Assert.False(site.HasPhoto(uploaded));

        await admin.Press("/account/profile", "Delete photo");
        Assert.Null(await PhotoOf(Site.Owner));

        Task<Page> UseLink(string link) => admin.Send("/account/profile", "/account/photo/link", ("Photo", link));
    }

    [Fact]
    public async Task A_photo_that_something_else_uses_is_not_deleted()
    {
        var (owner, other) = (NewEmail(), NewEmail());
        var ownerBrowser = site.Open();
        await ownerBrowser.SendPhoto("/account/register", Photo, [.. Person(owner), .. Password]);
        var photo = (await PhotoOf(owner))!;

        // An admin gives an employee the same photo, then deletes the employee.
        var admin = await site.OpenAsOwner();
        await admin.Send("/team/add", [.. Person(other), .. Password, ("Photo", photo)]);
        await admin.Press("/team", "Delete Photo Person");
        Assert.True(site.HasPhoto(photo));

        // A dish keeps it too.
        await admin.Send("/menu/add", Dish("Borrowed", photo));
        await ownerBrowser.Press("/account/profile", "Delete photo");
        Assert.True(site.HasPhoto(photo));

        await admin.Press("/menu", "Delete Borrowed");
        Assert.False(site.HasPhoto(photo));
    }

    [Fact]
    public async Task Only_photos_this_site_keeps_are_ever_deleted()
    {
        var keep = Path.Combine(site.PhotoFolder, "keep.txt");
        var outside = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.webp");
        await File.WriteAllTextAsync(keep, "x");
        await File.WriteAllTextAsync(outside, "x");
        var browser = await site.OpenAsOwner();

        foreach (var link in new[] { "/photos/keep.txt", $"/photos/../{Path.GetFileName(outside)}", $"/photos/..%2F{Path.GetFileName(outside)}", "/img/dishes/koshari.jpg" })
        {
            Assert.Equal("/account/profile", (await browser.Send("/account/profile", "/account/photo/link", ("Photo", link))).Location);
            Assert.Equal("/account/profile", (await browser.Press("/account/profile", "Delete photo")).Location);
        }

        Assert.True(File.Exists(keep) && File.Exists(outside));
        Assert.Equal(200, (int)(await browser.Download("/img/dishes/koshari.jpg")).StatusCode);
        File.Delete(keep);
        File.Delete(outside);
    }

    [Theory]
    [InlineData("/photos")]
    [InlineData("/photos/")]
    [InlineData("/photos/../appsettings.json")]
    [InlineData("/photos/..%2Fappsettings.json")]
    [InlineData("/photos/%2e%2e/appsettings.json")]
    [InlineData("/photos/00000000000000000000000000000000.webp")]
    public async Task The_photo_folder_shows_nothing_else(string path) => Assert.Equal(404, (int)(await site.Open().Download(path)).StatusCode);

    [Fact]
    public async Task Changing_a_profile_is_recorded_without_the_details()
    {
        var email = NewEmail();
        var browser = site.Open();
        await browser.Register(email);
        await browser.SendOwnPhoto(Photo);
        await browser.SendOwnPhoto([1, 2, 3]);
        await browser.Send("/account/phone", ("Phone", Site.NewPhone()));
        await browser.Press("/account/profile", "Delete photo");

        Assert.Equal(["SignUp ok", "EditProfile ok", "EditProfile photo.unreadable", "EditProfile ok", "EditProfile ok"], await site.History(email));
        var entry = await site.Db(db => db.Activities.FirstAsync(a => a.Email == email && a.Kind == ActivityKind.EditProfile));
        Assert.Null(entry.Subject);
        Assert.Contains("Photo or mobile number change", (await (await site.OpenAsOwner()).Get($"/dashboard/activity?kind=accounts&q={email}")).Text);
        await site.RemovePerson(email);
    }

    private static (string, string)[] Person(string email) => [("FullName", "Photo Person"), ("Email", email), ("BirthDate", "1999-05-30")];

    private static (string, string)[] Password => [("Password", "correct horse"), ("ConfirmPassword", "correct horse")];

    private static string NewEmail() => $"{Guid.NewGuid():N}@example.test";

    private Task<string?> PhotoOf(string email) => site.Db(db => db.Users.Where(u => u.Email == email).Select(u => u.Photo).SingleAsync());

    private static byte[] Draw()
    {
        using var surface = SKSurface.Create(new SKImageInfo(2000, 1000));
        surface.Canvas.Clear(SKColors.Teal);
        using var image = surface.Snapshot();
        return image.Encode(SKEncodedImageFormat.Jpeg, 80).ToArray();
    }
}
