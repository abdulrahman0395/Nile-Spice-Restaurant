using Microsoft.Extensions.DependencyInjection;
using NileSpice.Application;
using NileSpice.Application.Abstractions;
using NileSpice.Application.Abstractions.Identity;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Application.Menu;
using NileSpice.Application.Team;
using NileSpice.Domain.Activities;
using NileSpice.Domain.Common;
using NileSpice.Domain.Dishes;
using NileSpice.Domain.Restaurant;
using NileSpice.Domain.Users;
using NileSpice.Infrastructure.Activities;

namespace NileSpice.UnitTests;

public class ActivityTests
{
    private static readonly DishDetails Good = new(new LocalizedText("Koshari", "كشري"), new LocalizedText("Rice"), 85, 2, "/a.jpg");
    private readonly FakeDishes _dishes = new();
    private readonly FakeLog _log = new();

    private ISender SenderFor(ICurrentUser user)
    {
        var services = new ServiceCollection().AddLogging().AddApplication();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(user);
        services.AddSingleton<ISignInService>(new FakeSignIn());
        services.AddSingleton<IActivityLog>(_log);
        services.AddSingleton<IDishRepository>(_dishes);
        services.AddSingleton<IUnitOfWork>(_dishes);
        services.AddSingleton<ICourseRepository>(new FakeCourses());
        services.AddSingleton<IPhotoStore>(new FakePhotos());
        services.AddSingleton<IMenuReader>(new FakeMenu());
        return services.BuildServiceProvider().GetRequiredService<ISender>();
    }

    [Fact]
    public async Task Work_that_succeeded_is_recorded_with_who_did_it()
    {
        await SenderFor(new FakeUser(Ids.Of(7), Roles.Owner)).Send(new AddDishCommand(Good));

        Assert.Equal([(new TrackedAction(ActivityKind.AddDish, Ids.Of(7), Subject: "Koshari"), "")], _log.Entries);
    }

    [Fact]
    public async Task Work_that_failed_is_recorded_with_the_reason()
    {
        await SenderFor(new FakeUser(Ids.Of(7), Roles.Owner)).Send(new DeleteDishCommand(404));

        Assert.Equal([(new TrackedAction(ActivityKind.DeleteDish, Ids.Of(7)), "dish.not-found")], _log.Entries);
    }

    [Fact]
    public async Task A_crash_is_recorded_and_still_reported()
    {
        // No IUserAccounts is registered, so the handler can't be built.
        var sender = SenderFor(new FakeUser(Ids.Of(7), Roles.Owner));

        await Assert.ThrowsAsync<InvalidOperationException>(() => sender.Send(new DeleteEmployeeCommand(Ids.Of(1))));
        Assert.Equal([(new TrackedAction(ActivityKind.DeleteEmployee, Ids.Of(7)), "account.unknown")], _log.Entries);
    }

    [Fact]
    public async Task Reading_and_refused_requests_are_not_recorded()
    {
        await SenderFor(new FakeUser(Ids.Of(7), Roles.Owner)).Send(new GetMenuQuery());
        await SenderFor(new FakeUser(Ids.Of(7), Roles.Customer)).Send(new AddDishCommand(Good));
        await SenderFor(new FakeUser(Ids.Of(7), Roles.Owner)).Send(new AddEmployeeCommand("", "nope", null, "short", Roles.Waiter, null));

        Assert.Empty(_log.Entries);
    }

    [Fact]
    public void Every_command_is_tracked()
    {
        // These two write to the history themselves, because only they know who it was.
        string[] special = ["ExternalSignInCommand", "CompleteExternalSignUpCommand"];
        var commands = typeof(ISender).Assembly.GetTypes().Where(t => t is { IsClass: true, IsAbstract: false } && t.Name.EndsWith("Command")).ToList();

        Assert.True(commands.Count >= 15);
        Assert.Equal(special.Order(), commands.Where(c => !c.IsAssignableTo(typeof(ITracked))).Select(c => c.Name).Order());
    }

    [Fact]
    public void Long_text_from_outside_is_cut_to_fit()
    {
        var long_ = new string('x', 5000);

        var entry = ActivityEntry.Create(DateTimeOffset.UtcNow, ActivityKind.SignIn, long_, null, long_, long_, long_, long_, long_);

        Assert.False(entry.Succeeded);
        Assert.Equal((256, 256, 64, 64, 64, 64),
            (entry.Email!.Length, entry.Subject!.Length, entry.Method!.Length, entry.Reason!.Length, entry.IpAddress!.Length, entry.Device!.Length));
    }

    [Theory]
    [InlineData("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0.0.0 Safari/537.36", "Chrome, Windows")]
    [InlineData("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0.0.0 Safari/537.36 Edg/140.0.0.0", "Edge, Windows")]
    [InlineData("Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.0 Mobile/15E148 Safari/604.1", "Safari, iPhone")]
    [InlineData("Mozilla/5.0 (Linux; Android 15) AppleWebKit/537.36 (KHTML, like Gecko) SamsungBrowser/28.0 Chrome/130.0.0.0 Mobile Safari/537.36", "Samsung Internet, Android")]
    [InlineData("Mozilla/5.0 (X11; Linux x86_64; rv:140.0) Gecko/20100101 Firefox/140.0", "Firefox, Linux")]
    [InlineData("Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.0 Safari/605.1.15", "Safari, Mac")]
    [InlineData("curl/8.0", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Devices_get_short_names(string? userAgent, string? expected) => Assert.Equal(expected, DeviceName.From(userAgent));

    [Fact]
    public void Every_day_of_the_year_starts_on_that_day_in_Cairo()
    {
        for (var date = new DateOnly(2026, 1, 1); date.Year == 2026; date = date.AddDays(1))
        {
            var start = CairoTime.StartOf(date);
            Assert.Equal(date, CairoTime.DateOf(start));
            Assert.Equal(date.AddDays(-1), CairoTime.DateOf(start.AddMinutes(-1)));
        }
    }
}
