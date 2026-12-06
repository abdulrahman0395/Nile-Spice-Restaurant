using NileSpice.Application.Abstractions;
using NileSpice.Application.Abstractions.Identity;
using NileSpice.Application.Menu;
using NileSpice.Application.Reviews;
using NileSpice.Domain.Common;
using NileSpice.Domain.Dishes;

namespace NileSpice.UnitTests;

/// <summary>Account ids for tests that need a few different people.</summary>
internal static class Ids
{
    public static Guid Of(int person) => new(person, 0, 0, new byte[8]);

    public static Guid? Of(int? person) => person is null ? null : Of(person.Value);
}

internal sealed class FakeUser(Guid? id, params string[] roles) : ICurrentUser
{
    public Guid? Id => id;

    public string? FullName => null;

    public string? Photo => null;

    public bool IsInRole(string role) => roles.Contains(role);
}

internal sealed class FakeSignIn : ISignInService
{
    public bool SessionEnded { get; init; }

    public Task<bool> IsSessionGoodAsync(CancellationToken cancellationToken) => Task.FromResult(!SessionEnded);

    public Task<SignInOutcome> SignInAsync(string login, string password, bool remember, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task SignInAsync(Guid userId, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task RefreshAsync(Guid userId, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task SignOutAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
}

internal sealed class FakeLog : IActivityLog
{
    public List<(TrackedAction Action, string Reason)> Entries { get; } = [];

    public Task RecordAsync(TrackedAction action, Result result)
    {
        Entries.Add((action, string.Join(",", result.Errors.Select(e => e.Code))));
        return Task.CompletedTask;
    }
}

internal sealed class FakeDishes : IDishRepository, IUnitOfWork
{
    public List<Dish> Items { get; } = [];

    public int Saves { get; private set; }

    public bool IsDown { get; set; }

    public Task<Dish?> FindAsync(int id, CancellationToken cancellationToken) => Task.FromResult(Items.Find(d => d.Id == id));

    public Task<int> CountAsync(CancellationToken cancellationToken) => Task.FromResult(Items.Count);

    public void Add(Dish dish) => Items.Add(dish);

    public void Remove(Dish dish) => Items.Remove(dish);

    public Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        if (IsDown) throw new TimeoutException();
        Saves++;
        return Task.CompletedTask;
    }
}

internal sealed class FakeCourses(params Course[] courses) : ICourseRepository
{
    public List<Course> Items { get; } = [.. courses];

    /// <summary>The fake courses have no ids, so this decides which ones exist.</summary>
    public Func<int, bool> Exists { get; set; } = _ => true;

    public Task<List<Course>> ListAsync(CancellationToken cancellationToken) => Task.FromResult(Items.OrderBy(c => c.Position).ToList());

    public Task<bool> ExistsAsync(int id, CancellationToken cancellationToken) => Task.FromResult(Exists(id));

    public void Add(Course course) => Items.Add(course);

    public Task<bool> RemoveAsync(int id, CancellationToken cancellationToken) => throw new NotSupportedException();
}

internal sealed class FakePhotos : IPhotoStore
{
    public const string Saved = "/photos/new.webp";

    public Result<string> Answer { get; set; } = Saved;

    public int Saves { get; private set; }

    public List<string> Deleted { get; } = [];

    public Task<Result<string>> SaveAsync(PhotoUpload upload, CancellationToken cancellationToken)
    {
        Saves++;
        return Task.FromResult(Answer);
    }

    public Task DeleteIfUnusedAsync(string? link, CancellationToken cancellationToken)
    {
        if (link is not null) Deleted.Add(link);
        return Task.CompletedTask;
    }
}

internal sealed class FakeSite : ISiteContent
{
    public SiteContent Current { get; private set; } = SiteContent.Default;

    public int Saves { get; private set; }

    public Task ChangeAsync(Func<SiteContent, SiteContent> change, CancellationToken cancellationToken)
    {
        Current = change(Current);
        Saves++;
        return Task.CompletedTask;
    }
}

internal sealed class FakeMenu(params DishDetails[] dishes) : IMenuReader
{
    public List<CourseDto> Courses { get; } = [];

    /// <summary>Whose stars were asked for each time the menu was read.</summary>
    public List<Guid?> Customers { get; } = [];

    public Task<IReadOnlyList<MenuItem>> ListAsync(Guid? customerId, CancellationToken cancellationToken)
    {
        Customers.Add(customerId);
        return Task.FromResult<IReadOnlyList<MenuItem>>(
            [.. dishes.Select(d => new MenuItem(DishDto.From(Dish.Create(d).Value), new RatingSummary(0, 0), null))]);
    }

    public Task<IReadOnlyList<MenuItem>> ListTopAsync(int count, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<IReadOnlyList<CourseDto>> ListCoursesAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<CourseDto>>(Courses);
}
