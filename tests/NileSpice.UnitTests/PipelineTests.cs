using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using NileSpice.Application;
using NileSpice.Application.Abstractions;
using NileSpice.Application.Abstractions.Identity;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Application.Accounts;
using NileSpice.Application.Bookings;
using NileSpice.Application.Dashboard;
using NileSpice.Application.Menu;
using NileSpice.Application.Reviews;
using NileSpice.Application.Messaging;
using NileSpice.Application.People;
using NileSpice.Application.Site;
using NileSpice.Application.Staff;
using NileSpice.Application.Team;
using NileSpice.Domain.Common;
using NileSpice.Domain.Dishes;
using NileSpice.Domain.Users;

namespace NileSpice.UnitTests;

public class PipelineTests
{
    private static readonly DishDetails Good = new(new LocalizedText("Koshari"), new LocalizedText("Rice"), 85, 2, "/a.jpg");
    private readonly FakeDishes _dishes = new();
    private readonly FakeMenu _menu = new(
        Good with { Name = new LocalizedText("Tea"), CourseId = 4 }, Good,
        Good with { Name = new LocalizedText("Ful"), CourseId = 9 }, Good with { Name = new LocalizedText("Kofta") });

    private readonly FakeCourses _courses = new(
        Course.Create(new LocalizedText("Starters", "المقبلات"), 1).Value, Course.Create(new LocalizedText("Drinks"), 5).Value);

    private readonly FakePhotos _photos = new();
    private static readonly PhotoUpload Upload = new(Stream.Null, 1);

    private ISender SenderFor(ICurrentUser user, bool sessionEnded = false)
    {
        var services = new ServiceCollection().AddLogging().AddApplication();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(user);
        services.AddSingleton<ISignInService>(new FakeSignIn { SessionEnded = sessionEnded });
        services.AddSingleton<IActivityLog>(new FakeLog());
        services.AddSingleton<IDishRepository>(_dishes);
        services.AddSingleton<IUnitOfWork>(_dishes);
        services.AddSingleton<IMenuReader>(_menu);
        services.AddSingleton<ICourseRepository>(_courses);
        services.AddSingleton<IPhotoStore>(_photos);
        return services.BuildServiceProvider().GetRequiredService<ISender>();
    }

    [Fact]
    public async Task An_admin_can_add_a_dish()
    {
        var result = await SenderFor(new FakeUser(Ids.Of(1), Roles.Owner)).Send(new AddDishCommand(Good));

        Assert.True(result.IsSuccess);
        Assert.Equal((1, 1), (_dishes.Items.Count, _dishes.Saves));
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData(2, Roles.Waiter)]
    [InlineData(3, Roles.Customer)]
    public async Task Others_cannot_even_if_a_controller_forgot_to_check(int? id, string role)
    {
        var result = await SenderFor(new FakeUser(Ids.Of(id), role)).Send(new AddDishCommand(Good));

        Assert.True(result.Has(ErrorKind.Forbidden));
        Assert.Empty(_dishes.Items);
    }

    [Fact]
    public async Task A_session_that_ended_can_read_but_not_change_anything()
    {
        _menu.Courses.Add(new CourseDto(2, new LocalizedText("Mains"), 1));
        var ended = SenderFor(new FakeUser(Ids.Of(1), Roles.Owner), sessionEnded: true);

        Assert.True((await ended.Send(new AddDishCommand(Good))).Has(ErrorKind.Forbidden));
        Assert.Empty(_dishes.Items);
        Assert.Single((await ended.Send(new ListCoursesQuery())).Value);
        Assert.True((await ended.Send(new GetMenuQuery())).IsSuccess);
    }

    [Fact]
    public async Task A_bad_dish_is_not_saved()
    {
        var result = await SenderFor(new FakeUser(Ids.Of(1), Roles.Owner)).Send(new AddDishCommand(Good with { Price = -5 }));

        Assert.Equal(DishErrors.PriceOutOfRange, Assert.Single(result.Errors));
        Assert.Equal((0, 0), (_dishes.Items.Count, _dishes.Saves));
    }

    [Fact]
    public async Task The_menu_is_grouped_by_course_in_the_order_the_admin_chose()
    {
        _menu.Courses.AddRange([Course(9, "Starters"), Course(2, "Mains"), Course(7, "Nothing yet"), Course(4, "Drinks")]);

        var menu = await SenderFor(new FakeUser(null)).Send(new GetMenuQuery());

        Assert.Equal(
            ["Starters: Ful", "Mains: Koshari, Kofta", "Drinks: Tea"],
            menu.Value.Select(c => $"{c.Course.Name.English}: {string.Join(", ", c.Dishes.Select(d => d.Dish.Name.English))}"));

        static CourseDto Course(int id, string name) => new(id, new LocalizedText(name), 1);
    }

    [Fact]
    public async Task A_dish_needs_a_course_that_exists()
    {
        _courses.Exists = id => id != 2;

        var result = await SenderFor(new FakeUser(Ids.Of(1), Roles.Owner)).Send(new AddDishCommand(Good));

        Assert.Equal(DishErrors.CourseInvalid, Assert.Single(result.Errors));
        Assert.Equal((0, 0), (_dishes.Items.Count, _dishes.Saves));
    }

    [Fact]
    public async Task A_new_course_goes_last()
    {
        Assert.True((await SenderFor(new FakeUser(Ids.Of(1), Roles.Owner)).Send(new AddCourseCommand(new LocalizedText("Soups")))).IsSuccess);

        Assert.Equal(["Starters 1", "Drinks 5", "Soups 6"], _courses.Items.Select(c => $"{c.Name.English} {c.Position}"));
        Assert.Equal(1, _dishes.Saves);
    }

    [Theory]
    [InlineData("starters", null, "course.name.taken")]
    [InlineData("Appetizers", "المقبلات", "course.name.taken")]
    [InlineData("", null, "course.name.required")]
    public async Task A_bad_course_is_not_saved(string english, string? arabic, string code)
    {
        var result = await SenderFor(new FakeUser(Ids.Of(1), Roles.Owner)).Send(new AddCourseCommand(new LocalizedText(english, arabic)));

        Assert.Equal([code], result.Errors.Select(e => e.Code));
        Assert.Equal((2, 0), (_courses.Items.Count, _dishes.Saves));
    }

    [Fact]
    public async Task An_uploaded_photo_is_used_instead_of_the_link()
    {
        var sender = SenderFor(new FakeUser(Ids.Of(1), Roles.Owner));

        await sender.Send(new AddDishCommand(Good, Upload));
        Assert.Equal(FakePhotos.Saved, _dishes.Items[0].Photo);
        Assert.Empty(_photos.Deleted);

        // Choosing another link makes the uploaded photo useless.
        await sender.Send(new EditDishCommand(0, Good));
        Assert.Equal("/a.jpg", _dishes.Items[0].Photo);
        Assert.Equal([FakePhotos.Saved], _photos.Deleted);

        await sender.Send(new EditDishCommand(0, Good with { Price = 90 }));
        Assert.Single(_photos.Deleted);
    }

    [Fact]
    public async Task An_uploaded_photo_goes_when_the_work_fails()
    {
        _courses.Exists = _ => false;
        await SenderFor(new FakeUser(Ids.Of(1), Roles.Owner)).Send(new AddDishCommand(Good, Upload));
        Assert.Equal([FakePhotos.Saved], _photos.Deleted);

        // A crash too.
        _courses.Exists = _ => true;
        _dishes.IsDown = true;
        await Assert.ThrowsAsync<TimeoutException>(() => SenderFor(new FakeUser(Ids.Of(1), Roles.Owner)).Send(new AddDishCommand(Good, Upload)));
        Assert.Equal([FakePhotos.Saved, FakePhotos.Saved], _photos.Deleted);
    }

    [Fact]
    public async Task A_photo_that_cannot_be_opened_stops_everything()
    {
        _photos.Answer = PhotoErrors.Unreadable;

        var result = await SenderFor(new FakeUser(Ids.Of(1), Roles.Owner)).Send(new AddDishCommand(Good, Upload));

        Assert.Equal(PhotoErrors.Unreadable, Assert.Single(result.Errors));
        Assert.Empty(_dishes.Items);
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData(3, Roles.Customer)]
    public async Task Nothing_is_kept_from_people_who_may_not_upload(int? id, string role)
    {
        await SenderFor(new FakeUser(Ids.Of(id), role)).Send(new AddDishCommand(Good, Upload));
        Assert.True((await SenderFor(new FakeUser(null)).Send(new UploadPhotoCommand(Upload))).Has(ErrorKind.Forbidden));

        Assert.Equal(0, _photos.Saves);
    }

    [Fact]
    public async Task Only_customers_have_stars_of_their_own_on_the_menu()
    {
        await SenderFor(new FakeUser(null)).Send(new GetMenuQuery());
        await SenderFor(new FakeUser(Ids.Of(1), Roles.Owner)).Send(new GetMenuQuery());
        await SenderFor(new FakeUser(Ids.Of(2), Roles.Waiter)).Send(new GetMenuQuery());
        await SenderFor(new FakeUser(Ids.Of(3), Roles.Customer)).Send(new GetMenuQuery());

        Assert.Equal([null, null, null, Ids.Of(3)], _menu.Customers);
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData(2, Roles.Waiter)]
    [InlineData(3, Roles.Customer)]
    public async Task Only_admins_use_a_link_as_their_photo(int? id, string role) =>
        // No IUserAccounts is registered, so reaching the handler would throw.
        Assert.True((await SenderFor(new FakeUser(Ids.Of(id), role)).Send(new UsePhotoLinkCommand("/a.jpg"))).Has(ErrorKind.Forbidden));

    [Theory]
    [InlineData(null, "")]
    [InlineData(1, Roles.Owner)]
    [InlineData(2, Roles.Waiter)]
    public async Task Only_customers_rate_and_comment(int? id, string role)
    {
        // No rating repository is registered, so reaching the handler would throw.
        Assert.True((await SenderFor(new FakeUser(Ids.Of(id), role)).Send(new RateCommand(1, 5, null))).Has(ErrorKind.Forbidden));
        Assert.True((await SenderFor(new FakeUser(Ids.Of(id), role)).Send(new RemoveRatingCommand(1))).Has(ErrorKind.Forbidden));
        Assert.True((await SenderFor(new FakeUser(Ids.Of(id), role)).Send(new RateCommand(null, 5, "x"))).Has(ErrorKind.Forbidden));
    }

    [Fact]
    public async Task Bad_input_stops_before_the_handler()
    {
        // No IUserAccounts is registered, so reaching the handler would throw.
        var result = await SenderFor(new FakeUser(null)).Send(
            new AddEmployeeCommand("", "nope", null, "short", Roles.Waiter, "javascript:x"));
        Assert.True(result.Has(ErrorKind.Forbidden));

        result = await SenderFor(new FakeUser(Ids.Of(1), Roles.Owner)).Send(new AddEmployeeCommand("", "nope", null, "short", Roles.Customer, "javascript:x", "12"));
        Assert.Equal(
            ["account.email.invalid", "account.password.short", "person.birth-date.required", "person.name.required", "person.phone.invalid", "person.role.unknown", "photo.invalid"],
            result.Errors.Select(e => e.Code).Order());
    }

    [Fact]
    public void Only_these_requests_are_open_to_visitors()
    {
        Type[] open =
        [
            typeof(GetMenuQuery), typeof(GetTopDishesQuery), typeof(GetDishQuery), typeof(GetReviewsQuery), typeof(GetBookingFloorQuery),
            typeof(RegisterCommand), typeof(SignInCommand), typeof(SignOutCommand),
            typeof(ForgotPasswordCommand), typeof(ResetPasswordCommand),
            typeof(ExternalSignInCommand), typeof(GetPendingExternalProfileQuery), typeof(CompleteExternalSignUpCommand)
        ];

        var unlocked = Requests().Where(t => t.GetCustomAttribute<RequireSignInAttribute>() is null);

        Assert.Equal(open.Select(t => t.Name).Order(), unlocked.Select(t => t.Name).Order());
    }

    [Fact]
    public void Staff_requests_name_their_roles()
    {
        string[] Allowed(Type request) => [.. request.GetCustomAttribute<RequireSignInAttribute>()!.Roles.Order()];

        var expected = new (string[] Who, Type[] Requests)[]
        {
            ([Roles.Owner],
             [typeof(SaveLookCommand), typeof(ListActivityQuery),
              typeof(GetPersonQuery), typeof(AddPersonCommand), typeof(EditPersonCommand), typeof(DeletePersonCommand)]),
            ([Roles.Manager, Roles.Owner],
             [typeof(DeleteDishCommand), typeof(AddEmployeeCommand), typeof(EditEmployeeCommand), typeof(DeleteEmployeeCommand), typeof(GetEmployeeQuery),
              typeof(UsePhotoLinkCommand), typeof(GetDashboardQuery), typeof(ListUsersQuery), typeof(GetUserActivityQuery),
              typeof(GetPartQuery), typeof(SaveWelcomeCommand), typeof(SaveDishesCommand), typeof(SaveStoryCommand), typeof(SaveVisitCommand),
              typeof(SaveHoursCommand), typeof(SaveFooterCommand), typeof(ResetPartCommand),
              typeof(ListWordsQuery), typeof(GetWordQuery), typeof(SaveWordsCommand), typeof(ResetWordCommand),
              typeof(ChangeRoleCommand), typeof(LockPersonCommand), typeof(UnlockPersonCommand),
              typeof(ListPlacesQuery), typeof(AddPlaceCommand), typeof(EditPlaceCommand), typeof(MovePlaceCommand), typeof(RemovePlaceCommand)]),
            ([Roles.Chef, Roles.Manager, Roles.Owner],
             [typeof(AddDishCommand), typeof(EditDishCommand),
              typeof(ListCoursesQuery), typeof(AddCourseCommand), typeof(RenameCourseCommand), typeof(MoveCourseCommand), typeof(DeleteCourseCommand)]),
            ([Roles.Host, Roles.Manager, Roles.Owner, Roles.Waiter], [typeof(ListDayBookingsQuery), typeof(MarkArrivedCommand)]),
            ([Roles.Chef, Roles.Host, Roles.Manager, Roles.Owner, Roles.Waiter], [typeof(GetTeamQuery), typeof(GetStaffSummaryQuery)]),
            ([Roles.Customer], [typeof(RateCommand), typeof(RemoveRatingCommand), typeof(BookTableCommand), typeof(ListMyBookingsQuery)])
        };

        Assert.All(expected, group => Assert.All(group.Requests, t => Assert.Equal((t.Name, string.Join(" ", group.Who)), (t.Name, string.Join(" ", Allowed(t))))));

        // Nothing that names roles is left out above.
        var naming = Requests().Where(t => t.GetCustomAttribute<RequireSignInAttribute>()?.Roles.Count > 0);
        Assert.Equal(naming.Select(t => t.Name).Order(), expected.SelectMany(g => g.Requests).Select(t => t.Name).Order());

        // Whose booking it is decides, so the handlers check it.
        Assert.All([typeof(CancelBookingCommand), typeof(GetBookingQuery)], t => Assert.Empty(Allowed(t)));
    }

    [Fact]
    public void Every_request_has_exactly_one_handler()
    {
        var services = new ServiceCollection().AddApplication();

        Assert.All(Requests(), request =>
        {
            var contract = request.GetInterfaces().Single(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IRequest<>));
            var handler = typeof(IRequestHandler<,>).MakeGenericType(request, contract.GetGenericArguments()[0]);
            Assert.Single(services, s => s.ServiceType == handler);
        });
    }

    private static IEnumerable<Type> Requests() => typeof(ISender).Assembly.GetTypes().Where(t =>
        t is { IsClass: true, IsAbstract: false }
        && t.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IRequest<>)));
}
