using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NileSpice.Application.Abstractions;
using NileSpice.Domain.Activities;
using NileSpice.Domain.Common;
using NileSpice.Domain.Users;
using NileSpice.Infrastructure.Identity;
using NileSpice.Infrastructure.Persistence;

namespace NileSpice.IntegrationTests;

/// <summary>The whole site on a throwaway database. Only Google and the mail server are stand-ins.</summary>
public class Site : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string Owner = "admin@nilespice.test";
    public const string Manager = "mariam@nilespice.test";
    public const string Chef = "youssef@nilespice.test";
    public const string Host = "salma@nilespice.test";
    public const string Waiter = "omar@nilespice.test";
    public const string Customer = "customer@nilespice.test";
    public const string OwnerPassword = "owner of the tests";
    public const string StaffPassword = "staff of the tests";
    public const string CustomerPassword = "Guest123!";

    private readonly string _connection =
        $@"Server=(localdb)\MSSQLLocalDB;Database=NileSpiceTests_{Guid.NewGuid():N};Trusted_Connection=True;TrustServerCertificate=True";

    /// <summary>Where this site keeps uploaded photos. Deleted with the database.</summary>
    public string PhotoFolder { get; } = Path.Combine(Path.GetTempPath(), $"NileSpicePhotos_{Guid.NewGuid():N}");

    public SentEmails Emails { get; } = new();

    public SentMail Mail { get; } = new();

    public FakeProvider Provider { get; } = new();

    protected virtual bool WithProviderKeys => true;

    protected virtual bool WithDemoData => true;

    protected virtual bool WithAdmin => true;

    protected virtual bool WithDailyCleanup => false;

    protected virtual string LogFolder => "";

    protected virtual string LogLevel => "Fatal";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:NileSpice", _connection);
        builder.UseSetting("Site:PublicUrl", "https://nilespice.test");
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("Database:SeedDemoData", WithDemoData.ToString());
        builder.UseSetting("Logs:Folder", LogFolder);
        builder.UseSetting("Photos:Folder", PhotoFolder);
        builder.UseSetting("Serilog:MinimumLevel:Default", LogLevel);
        builder.UseSetting("Serilog:MinimumLevel:Override:Microsoft.AspNetCore", "Fatal");
        builder.UseSetting("Serilog:MinimumLevel:Override:Microsoft.EntityFrameworkCore", "Fatal");

        // Tests send the booking emails themselves, at the times they choose.
        builder.UseSetting("Email:QueueSeconds", "0");
        if (WithAdmin)
        {
            builder.UseSetting("FirstAdmin:FullName", "Demo Admin");
            builder.UseSetting("FirstAdmin:Email", Owner);
            builder.UseSetting("FirstAdmin:Password", OwnerPassword);
        }

        if (WithProviderKeys)
        {
            builder.UseSetting("Authentication:Google:ClientId", "google-id");
            builder.UseSetting("Authentication:Google:ClientSecret", "google-secret");
        }

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IAccountEmails>(Emails);
            services.AddSingleton<IEmailSender>(Mail);
            // Its first run comes as the site starts, and could forget the emails of the years-old bookings some tests make.
            if (!WithDailyCleanup) services.Remove(services.Single(s => s.ImplementationType?.Name == "ActivityCleanup"));
            services.Configure<GoogleOptions>(GoogleDefaults.AuthenticationScheme, o => o.BackchannelHttpHandler = Provider);
        });
    }

    public Browser Open(string language = "en", string host = "localhost") => new(CreateClient(new WebApplicationFactoryClientOptions
    {
        AllowAutoRedirect = false,
        BaseAddress = new Uri($"https://{host}")
    }), language);

    public async Task<Browser> OpenAs(string email, string password, string language = "en")
    {
        var browser = Open(language);
        Assert.Equal("/account/start", (await browser.SignIn(email, password)).Location);
        return browser;
    }

    public Task<Browser> OpenAsOwner() => OpenAs(Owner, OwnerPassword);

    /// <summary>Sees the day's bookings and lets guests in, nothing more. What employees used to be.</summary>
    public Task<Browser> OpenAsWaiter() => OpenAsStaff(Roles.Waiter);

    /// <summary>The sample staff have passwords nobody knows, so the one with this role gets a new one first.</summary>
    public async Task<Browser> OpenAsStaff(string role)
    {
        if (role == Roles.Owner) return await OpenAsOwner();

        var email = role switch { Roles.Manager => Manager, Roles.Chef => Chef, Roles.Host => Host, _ => Waiter };
        await using (var scope = Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var member = (await users.FindByEmailAsync(email))!;
            Assert.Equal([role], await users.GetRolesAsync(member));
            if (!await users.CheckPasswordAsync(member, StaffPassword))
            {
                await users.RemovePasswordAsync(member);
                Assert.True((await users.AddPasswordAsync(member, StaffPassword)).Succeeded);
            }
        }

        return await OpenAs(email, StaffPassword);
    }

    public Task<Browser> OpenAsTeamMember(string email, string password) => OpenAs(email, password);

    public Task<Browser> OpenAsCustomer() => OpenAs(Customer, CustomerPassword);

    public async Task<T> Db<T>(Func<AppDbContext, Task<T>> read)
    {
        await using var scope = Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    /// <summary>Sends the booking emails due by <paramref name="now"/>, the way the site does every half a minute.</summary>
    public async Task SendBookingEmails(DateTimeOffset now, CancellationToken stopping = default)
    {
        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IBookingMail>().SendDueAsync(now, stopping);
    }

    public Task<Guid> IdOf(string email) => Db(db => db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync());

    /// <summary>Puts a sample person's id in a link, such as "/team/{waiter}/edit".</summary>
    public async Task<string> Link(string path)
    {
        foreach (var (name, email) in new[] { ("owner", Owner), ("manager", Manager), ("chef", Chef), ("host", Host), ("waiter", Waiter) })
        {
            if (path.Contains($"{{{name}}}")) path = path.Replace($"{{{name}}}", (await IdOf(email)).ToString());
        }

        return path;
    }

    public Task<string[]> RolesOf(string email) => Db(db => (
        from user in db.Users
        join link in db.UserRoles on user.Id equals link.UserId
        join role in db.Roles on link.RoleId equals role.Id
        where user.Email == email
        select role.Name).ToArrayAsync());

    /// <summary>What the activity history says about one email, oldest first.</summary>
    public Task<string[]> History(string email) => Db(async db =>
        (await db.Activities.Where(a => a.Email == email).OrderBy(a => a.Id).ToListAsync()).Select(Describe).ToArray());

    /// <summary>A mobile number such as 01012345678 that no other test uses, since no two accounts can share one.</summary>
    public static string NewPhone(string network = "10") => $"0{network}{Random.Shared.Next(100_000_000):D8}";

    public static string Describe(ActivityEntry entry) => $"{entry.Kind} {(entry.Succeeded ? "ok" : entry.Reason)}";

    /// <summary>The tests share one site, so each removes the dishes it made.</summary>
    public Task<int> RemoveDish(string name) => Db(db => db.Dishes.Where(d => d.Name.English == name).ExecuteDeleteAsync());

    public bool HasPhoto(string link) => File.Exists(Path.Combine(PhotoFolder, Path.GetFileName(link)));

    public int CountPhotos() => Directory.GetFiles(PhotoFolder).Length;

    public async Task RemovePerson(string email)
    {
        var photo = await Db(db => db.Users.Where(u => u.Email == email).Select(u => u.Photo).SingleAsync());
        await Db(db => db.Users.Where(u => u.Email == email).ExecuteDeleteAsync());
        if (photo is not null && photo.StartsWith("/photos/")) File.Delete(Path.Combine(PhotoFolder, Path.GetFileName(photo)));
    }

    /// <summary>A database connection that doesn't start the site.</summary>
    public AppDbContext OpenDatabase() => new(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(_connection).Options);

    public virtual Task InitializeAsync() => Task.CompletedTask;

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        if (Directory.Exists(PhotoFolder)) Directory.Delete(PhotoFolder, recursive: true);
        await using var db = OpenDatabase();
        await db.Database.EnsureDeletedAsync();
    }
}

[CollectionDefinition("site")]
public class SiteCollection : ICollectionFixture<Site>;

/// <summary>Keeps every email instead of sending it. While down, it fails like a mail server that can't be reached.</summary>
public sealed class SentMail : IEmailSender
{
    public List<EmailMessage> All { get; } = [];

    public bool IsDown { get; set; }

    /// <summary>Runs as each email goes out, for tests that change something while the emails are being sent.</summary>
    public Func<EmailMessage, Task>? Sending { get; set; }

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        if (IsDown) throw new IOException("The mail server can't be reached.");
        if (Sending is not null) await Sending(message);
        All.Add(message);
    }
}

public sealed class SentEmails : IAccountEmails
{
    public List<(string To, string Link, Language Language)> All { get; } = [];

    public Task SendPasswordResetAsync(string toName, string toEmail, string link, Language language, CancellationToken cancellationToken)
    {
        All.Add((toEmail, link, language));
        return Task.CompletedTask;
    }
}

/// <summary>Answers like Google's servers do.</summary>
public sealed class FakeProvider : HttpMessageHandler
{
    public string UserJson { get; set; } = "{}";

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var json = request.RequestUri!.AbsolutePath.Contains("token")
            ? """{"access_token":"token","token_type":"Bearer","expires_in":3600}"""
            : UserJson;
        return Task.FromResult(new HttpResponseMessage { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") });
    }
}
