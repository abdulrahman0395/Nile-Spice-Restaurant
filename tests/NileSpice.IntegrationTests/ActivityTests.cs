using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NileSpice.Domain.Activities;
using NileSpice.Domain.Bookings;
using NileSpice.Infrastructure.Identity;

namespace NileSpice.IntegrationTests;

[Collection("site")]
public class ActivityTests(Site site)
{
    private static string NewEmail() => $"{Guid.NewGuid():N}@example.test";

    [Fact]
    public async Task Sign_ins_are_recorded_whether_they_work_or_not()
    {
        var email = NewEmail();
        await site.Open().Register(email);
        await site.Open().SignIn(email.ToUpperInvariant(), "correct horse");
        for (var i = 0; i < 5; i++) await site.Open().SignIn(email, "wrong-password");
        await site.Open().SignIn(email, "correct horse");

        var id = await site.Db(db => db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync());
        var entries = await site.Db(db => db.Activities.Where(a => a.UserId == id).OrderBy(a => a.Id).ToListAsync());

        Assert.Equal(
            ["SignUp ok", "SignIn ok", "SignIn account.sign-in.failed", "SignIn account.sign-in.failed", "SignIn account.sign-in.failed",
             "SignIn account.sign-in.failed", "SignIn account.locked", "SignIn account.locked"],
            entries.Select(Site.Describe));
        Assert.All(entries, e => Assert.Equal((email, "Password", "Chrome, Windows"), (e.Email, e.Method, e.Device)));
    }

    [Fact]
    public async Task A_try_with_an_unknown_email_is_recorded_without_an_account()
    {
        var email = NewEmail();
        await site.Open().SignIn(email, "wrong-password");
        await site.Open().Send("/account/forgot-password", ("Email", email));

        Assert.Equal(["SignIn account.sign-in.failed", "PasswordResetRequest ok"], await site.History(email));
        Assert.False(await site.Db(db => db.Activities.AnyAsync(a => a.Email == email && a.UserId != null)));
    }

    [Fact]
    public async Task The_account_remembers_when_it_was_made_and_last_used()
    {
        var email = NewEmail();
        var before = DateTimeOffset.UtcNow.AddSeconds(-5);
        var browser = site.Open();
        await browser.Register(email);
        var first = await Dates();
        Assert.InRange(first.Joined!.Value, before, DateTimeOffset.UtcNow.AddSeconds(5));
        Assert.InRange(first.LastSignIn!.Value, before, DateTimeOffset.UtcNow.AddSeconds(5));

        await site.Open().SignIn(email, "wrong-password");
        Assert.Equal(first, await Dates());

        await site.Open().SignIn(email, "correct horse");
        var second = await Dates();
        Assert.True(second.LastSignIn > first.LastSignIn);

        // Saving something else about the account leaves both dates alone.
        await browser.Send("/account/password", ("CurrentPassword", "correct horse"), ("NewPassword", "battery staple"), ("ConfirmPassword", "battery staple"));
        Assert.Equal(second, await Dates());

        Task<(DateTimeOffset? Joined, DateTimeOffset? LastSignIn)> Dates() => site.Db(async db =>
        {
            var user = await db.Users.AsNoTracking().SingleAsync(u => u.Email == email);
            return (user.CreatedAt, user.LastSignInAt);
        });
    }

    // Identity saves every column of a user, including ones it read a while ago.
    [Fact]
    public async Task Saving_an_account_keeps_its_dates()
    {
        var email = NewEmail();
        await site.Open().Register(email);
        using var scope = site.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var read = (await users.FindByEmailAsync(email))!;
        var later = new DateTimeOffset(2030, 1, 2, 3, 4, 5, TimeSpan.Zero);
        await site.Db(db => db.Users.Where(u => u.Email == email)
            .ExecuteUpdateAsync(set => set.SetProperty(u => u.CreatedAt, later).SetProperty(u => u.LastSignInAt, later)));
        Assert.True((await users.UpdateAsync(read)).Succeeded);

        var saved = await site.Db(db => db.Users.Where(u => u.Email == email).Select(u => new { u.CreatedAt, u.LastSignInAt }).SingleAsync());
        Assert.Equal((later, later), (saved.CreatedAt, saved.LastSignInAt));
    }

    [Fact]
    public async Task Account_changes_are_recorded_but_never_the_passwords()
    {
        var email = NewEmail();
        var browser = site.Open();
        await browser.Register(email);
        await browser.Send("/account/password", ("CurrentPassword", "nope-nope"), ("NewPassword", "battery staple"), ("ConfirmPassword", "battery staple"));
        await browser.Send("/account/password", ("CurrentPassword", "correct horse"), ("NewPassword", "battery staple"), ("ConfirmPassword", "battery staple"));
        await browser.Press("/menu", "Sign out");
        await site.Open().Send("/account/forgot-password", ("Email", email));
        var link = new Uri(site.Emails.All.Single(m => m.To == email).Link);
        var token = System.Web.HttpUtility.ParseQueryString(link.Query)["token"]!;
        foreach (var password in new[] { "third password", "fourth password" })
        {
            await site.Open().Send(link.PathAndQuery, "/account/reset-password",
                ("Email", email), ("Token", token), ("NewPassword", password), ("ConfirmPassword", password));
        }

        Assert.Equal(
            ["SignUp ok", "PasswordChange account.password.wrong", "PasswordChange ok", "SignOut ok", "PasswordResetRequest ok",
             "PasswordReset ok", "PasswordReset account.reset.invalid"],
            await site.History(email));

        var everything = string.Join(' ', await site.Db(async db => (await db.Activities.ToListAsync())
            .SelectMany(a => new[] { a.Email, a.Subject, a.Reason, a.Method, a.Device, a.IpAddress })));
        Assert.All(
            ["correct horse", "wrong-password", "nope-nope", "battery staple", "third password", Site.OwnerPassword, token],
            secret => Assert.DoesNotContain(secret, everything));
    }

    [Fact]
    public async Task Signing_out_without_being_signed_in_is_not_an_event()
    {
        var before = await SignOuts();
        await site.Open().Send("/", "/account/sign-out");
        Assert.Equal(before, await SignOuts());

        Task<int> SignOuts() => site.Db(db => db.Activities.CountAsync(a => a.Kind == ActivityKind.SignOut && a.UserId == null));
    }

    [Fact]
    public async Task Menu_changes_are_recorded()
    {
        var admin = await site.OpenAsOwner();
        (string, string)[] dish = [("IngredientsEn", "x"), ("Price", "45"), ("CourseId", "2"), ("Photo", "/img/a.jpg")];
        await admin.Send("/menu/add", [("NameEn", "Tracked dish"), .. dish]);
        var id = await site.Db(db => db.Dishes.Where(d => d.Name.English == "Tracked dish").Select(d => d.Id).SingleAsync());
        await admin.Send($"/menu/{id}/edit", [("NameEn", "Tracked dish two"), .. dish]);
        await admin.Press("/menu", "Delete Tracked dish two");

        var entries = await site.Db(db => db.Activities.Where(a => a.Subject!.StartsWith("Tracked dish")).OrderBy(a => a.Id).ToListAsync());
        Assert.Equal(["AddDish ok", "EditDish ok", "DeleteDish ok"], entries.Select(Site.Describe));
        Assert.All(entries, e => Assert.Equal(Site.Owner, e.Email));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_new_email_has_to_be_proven_again(bool change)
    {
        var email = NewEmail();
        var admin = await site.OpenAsOwner();
        await admin.Send("/team/add", ("FullName", "Proven One"), ("Email", email), ("BirthDate", "1999-05-30"),
            ("Password", "correct horse"), ("ConfirmPassword", "correct horse"));
        var id = await site.Db(db => db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync());
        await site.Db(db => db.Users.Where(u => u.Id == id).ExecuteUpdateAsync(set => set.SetProperty(u => u.EmailConfirmed, true)));

        var saved = change ? NewEmail() : email.ToUpperInvariant();
        await admin.Send($"/team/{id}/edit", ("FullName", "Proven One"), ("Email", saved), ("BirthDate", "1999-05-30"));

        var user = await site.Db(db => db.Users.SingleAsync(u => u.Id == id));
        await site.Db(db => db.Users.Where(u => u.Id == id).ExecuteDeleteAsync());
        Assert.Equal((saved, !change), (user.Email, user.EmailConfirmed));
    }

    [Fact]
    public async Task Team_changes_are_recorded_and_outlive_the_account()
    {
        var email = NewEmail();
        var admin = await site.OpenAsOwner();
        (string, string)[] person = [("Email", email), ("BirthDate", "1999-05-30"), ("Password", "correct horse"), ("ConfirmPassword", "correct horse")];
        await admin.Send("/team/add", [("FullName", "Tracked One"), .. person]);
        var id = await site.Db(db => db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync());
        await site.OpenAsTeamMember(email, "correct horse");
        await admin.Send($"/team/{id}/edit", [("FullName", "Tracked Two"), .. person[..2]]);
        await admin.Press("/team", "Delete Tracked Two");

        var entries = await site.Db(db => db.Activities.Where(a => a.Subject!.StartsWith("Tracked ") && a.Subject != "Tracked dish" && a.Subject != "Tracked dish two")
            .OrderBy(a => a.Id).ToListAsync());
        Assert.Equal(["AddEmployee ok", "EditEmployee ok", "DeleteEmployee ok"], entries.Select(Site.Describe));
        Assert.All(entries, e => Assert.Equal(Site.Owner, e.Email));

        Assert.False(await site.Db(db => db.Users.AnyAsync(u => u.Id == id)));
        Assert.Equal(["SignIn ok"], await site.History(email));
        Assert.Contains("No account", (await admin.Get($"/dashboard/activity?q={email}")).Text);
        Assert.Equal(404, (await admin.Get($"/dashboard/users/{id}")).Code);
    }

    [Fact]
    public async Task Opening_a_forbidden_page_is_recorded()
    {
        var email = NewEmail();
        var browser = site.Open();
        await browser.Register(email);

        await browser.Get("/dashboard/users?secret=1");
        await browser.Send("/", "/menu/1/delete");

        var blocked = await site.Db(db => db.Activities.Where(a => a.Email == email && a.Kind == ActivityKind.AccessDenied).OrderBy(a => a.Id).ToListAsync());
        Assert.Equal(["GET /dashboard/users", "POST /menu/1/delete"], blocked.Select(a => a.Subject));
        Assert.All(blocked, a => Assert.Equal("forbidden", a.Reason));
    }
}

public class ActivityProblemTests(SiteWithLogs site) : IClassFixture<SiteWithLogs>
{
    [Fact]
    public async Task Old_history_and_booking_emails_are_deleted_and_a_broken_history_never_stops_people()
    {
        var (over, recent) = (Booking.NewCode(), Booking.NewCode());
        await site.Db(async db =>
        {
            foreach (var days in new[] { 400, 366, 300 })
            {
                db.Activities.Add(ActivityEntry.Create(DateTimeOffset.UtcNow.AddDays(-days), ActivityKind.SignIn, null, null, $"{days}@old.test", null, null, null, null));
            }

            var userId = await db.Users.Where(u => u.Email == Site.Customer).Select(u => u.Id).SingleAsync();
            var place = await db.Places.Select(p => p.Id).FirstAsync();
            foreach (var (code, days) in new[] { (over, 31), (recent, 29) })
            {
                var startsAt = DateTimeOffset.UtcNow.AddDays(-days).AddHours(-2);
                db.Bookings.Add(Booking.Create(code, userId, startsAt, startsAt.AddHours(2), 2, null, [place], startsAt.AddDays(-1)).Value);
            }

            return await db.SaveChangesAsync();
        });

        // A second copy of the site starts up and cleans the shared database.
        await using (var second = site.WithWebHostBuilder(_ => { }))
        {
            second.CreateClient();
            for (var i = 0; i < 100 && (await Left() > 1 || await Owed(over) > 0); i++) await Task.Delay(100);
        }

        Assert.Equal("300@old.test", await site.Db(db => db.Activities.Where(a => a.Email!.EndsWith("@old.test")).Select(a => a.Email).SingleAsync()));
        Assert.Equal((0, 3), (await Owed(over), await Owed(recent)));

        await site.Db(db => db.Database.ExecuteSqlRawAsync("DROP TABLE Activities"));
        await site.OpenAsCustomer();
        Assert.Contains("Could not save SignIn in the activity history", site.ReadLogs());

        Task<int> Left() => site.Db(db => db.Activities.CountAsync(a => a.Email!.EndsWith("@old.test")));

        Task<int> Owed(string code) => site.Db(db => db.Set<BookingEmail>().CountAsync(e => e.Booking.Code == code));
    }
}

public sealed class SiteWithLogs : Site
{
    protected override bool WithDailyCleanup => true;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"NileSpiceLogs_{Guid.NewGuid():N}");

    protected override string LogFolder => _folder;

    protected override string LogLevel => "Information";

    public string ReadLogs()
    {
        var text = "";
        foreach (var path in Directory.GetFiles(_folder))
        {
            using var reader = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
            text += reader.ReadToEnd();
        }

        return text;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }
}

public class LoggedErrorTests(SiteWithLogs site) : IClassFixture<SiteWithLogs>
{
    [Fact]
    public void An_email_address_in_an_error_never_reaches_the_log()
    {
        // Some mail servers say the address back when they refuse an email, and a database error can quote the value it refused.
        var logger = site.Services.GetRequiredService<ILogger<LoggedErrorTests>>();
        var refused = new InvalidOperationException($"550 5.1.1 <{Site.Customer}>: Recipient address rejected", new IOException("Sent as some.one+site@gmail.com"));
        logger.LogWarning(refused, "Could not send the email");

        var log = site.ReadLogs();
        Assert.Contains("WRN LoggedErrorTests: Could not send the email", log);
        Assert.Contains("550 5.1.1 <[email]>: Recipient address rejected", log);
        Assert.Contains("Sent as [email]", log);
        Assert.DoesNotContain(Site.Customer, log);
        Assert.DoesNotContain("gmail.com", log);
    }
}

public class LogFileTests(SiteWithLogs site) : IClassFixture<SiteWithLogs>
{
    [Fact]
    public async Task The_log_file_says_what_happened_without_secrets()
    {
        var browser = await site.OpenAsCustomer();
        var id = await site.Db(db => db.Users.Where(u => u.Email == Site.Customer).Select(u => u.Id).SingleAsync());
        await site.Open().SignIn(Site.Customer, "wrong-password");
        await site.Open().Get("/account/reset-password?email=a@b.test&token=very-secret-token");
        await browser.Get("/staff");
        await site.Open().Get("/nothing%0A2026-01-01%20[ERR]%20faked");
        await site.Open().Get("/css/site.css");

        var log = site.ReadLogs();
        var lines = log.Split('\n');

        // Each line: the time to the second, the level, a short name for where it came from, and what happened.
        Assert.All(lines.Where(l => !string.IsNullOrWhiteSpace(l)), l => Assert.Matches(@"^\d{4}-\d\d-\d\d \d\d:\d\d:\d\d [+-]\d\d:\d\d (VRB|DBG|INF|WRN|ERR|FTL) [A-Za-z.]+: ", l));
        Assert.Contains(lines, l => l.Contains($" INF ActivityLog: SignIn worked: user {id}, Password"));
        Assert.Contains($"SignIn account.sign-in.failed: user {id}, Password", log);
        Assert.Contains($"AccessDenied forbidden: user {id}", log);
        Assert.Contains(lines, l => l.Contains(" INF Request: POST /account/sign-in answered 302"));
        Assert.Contains(lines, l => l.Contains($"GET /staff answered 302") && l.Contains($"user {id}"));
        Assert.Contains(lines, l => l.Contains(" WRN Request: GET /nothing 2026-01-01 [ERR] faked answered 404"));
        Assert.DoesNotContain(lines, l => l.StartsWith("2026-01-01"));

        Assert.All([Site.CustomerPassword, "wrong-password", "very-secret-token", Site.Customer, "site.css"], text => Assert.DoesNotContain(text, log));
    }
}
