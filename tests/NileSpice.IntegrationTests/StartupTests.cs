using System.Reflection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NileSpice.Application.Abstractions.Identity;

namespace NileSpice.IntegrationTests;

public sealed class SiteWithoutAdmin : Site
{
    protected override bool WithAdmin => false;
}

public class StartupTests(SiteWithoutAdmin site) : IClassFixture<SiteWithoutAdmin>
{
    private const string Boss = "boss@example.test";

    private static readonly string[] SamplePeople =
        [Site.Employee, "youssef@nilespice.test", "salma@nilespice.test", Site.Customer];

    [Fact]
    public async Task The_code_gives_nobody_an_admin_or_employee_password()
    {
        Assert.Equal(SamplePeople, await People());
        Assert.Equal(["Employee"], await site.RolesOf(Site.Employee));
        Assert.Equal(["Customer"], await site.RolesOf(Site.Customer));
        await site.OpenAsCustomer();

        // The admin comes from the private settings, also when the sample people are already there.
        await Restart(Boss);
        Assert.Equal([.. SamplePeople, Boss], await People());
        Assert.Equal(["Admin"], await site.RolesOf(Boss));
        await site.OpenAs(Boss, Site.AdminPassword);

        // Only one is ever made this way, and deleted sample people don't come back.
        await site.Db(db => db.Users.Where(u => u.Email != Boss).ExecuteDeleteAsync());
        await Restart("second@example.test");
        Assert.Equal([Boss], await People());

        // Employees get new long passwords each time a database is filled, so none can be read from the code.
        var employees = (await FillAgain()).Concat(await FillAgain()).Where(p => p.Key != Site.Customer).ToList();
        Assert.Equal(6, employees.Select(p => p.Value).Distinct().Count());
        Assert.All(employees, p => Assert.True(p.Value.Length >= 32));
    }

    private Task<List<string?>> People() => site.Db(db => db.Users.OrderBy(u => u.Id).Select(u => u.Email).ToListAsync());

    private async Task<Dictionary<string, string>> FillAgain()
    {
        await site.Db(db => db.Users.ExecuteDeleteAsync());
        var passwords = await Restart(adminEmail: "");
        Assert.Equal(SamplePeople, await People());
        return passwords;
    }

    /// <summary>Starts the site again and returns the accounts it made.</summary>
    private async Task<Dictionary<string, string>> Restart(string adminEmail)
    {
        var passwords = new Dictionary<string, string>();
        await using var restarted = site.WithWebHostBuilder(builder => builder
            .UseSetting("FirstAdmin:Email", adminEmail)
            .UseSetting("FirstAdmin:Password", Site.AdminPassword)
            .ConfigureTestServices(services =>
            {
                var real = services.Single(s => s.ServiceType == typeof(IUserAccounts)).ImplementationType!;
                services.AddScoped(provider => PasswordRecorder.Around((IUserAccounts)ActivatorUtilities.CreateInstance(provider, real), passwords));
            }));
        using var client = restarted.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        (await client.GetAsync(new Uri("/", UriKind.Relative))).EnsureSuccessStatusCode();
        return passwords;
    }
}

/// <summary>Notes the password of every account that is made, then lets the real code make it.</summary>
public class PasswordRecorder : DispatchProxy
{
    private IUserAccounts _real = null!;
    private Dictionary<string, string> _passwords = null!;

    public static IUserAccounts Around(IUserAccounts real, Dictionary<string, string> passwords)
    {
        var accounts = Create<IUserAccounts, PasswordRecorder>();
        var recorder = (PasswordRecorder)(object)accounts;
        recorder._real = real;
        recorder._passwords = passwords;
        return accounts;
    }

    protected override object? Invoke(MethodInfo? method, object?[]? args)
    {
        if (method!.Name == nameof(IUserAccounts.CreateAsync)) _passwords[((NewUser)args![0]!).Email] = (string)args[1]!;
        return method.Invoke(_real, args);
    }
}
