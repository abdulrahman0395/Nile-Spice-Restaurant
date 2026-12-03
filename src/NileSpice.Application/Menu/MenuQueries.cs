using NileSpice.Application.Abstractions.Identity;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Domain.Common;
using NileSpice.Domain.Dishes;
using NileSpice.Domain.Users;

namespace NileSpice.Application.Menu;

/// <summary>The whole menu, one course after another. Courses with no dishes are left out.</summary>
public sealed record GetMenuQuery : IQuery<IReadOnlyList<MenuCourse>>;

public sealed record GetTopDishesQuery(int Count) : IQuery<IReadOnlyList<MenuItem>>;

public sealed record GetDishQuery(int Id) : IQuery<DishDto>;

internal sealed class GetMenuHandler(IMenuReader menu, ICurrentUser currentUser) : IRequestHandler<GetMenuQuery, Result<IReadOnlyList<MenuCourse>>>
{
    public async Task<Result<IReadOnlyList<MenuCourse>>> Handle(GetMenuQuery request, CancellationToken cancellationToken)
    {
        var customerId = currentUser.IsInRole(Roles.Customer) ? currentUser.Id : null;
        var courses = await menu.ListCoursesAsync(cancellationToken);
        var items = (await menu.ListAsync(customerId, cancellationToken)).ToLookup(item => item.Dish.CourseId);
        return Result<IReadOnlyList<MenuCourse>>.Success(
            [.. courses.Where(course => items.Contains(course.Id)).Select(course => new MenuCourse(course, [.. items[course.Id]]))]);
    }
}

internal sealed class GetTopDishesHandler(IMenuReader menu) : IRequestHandler<GetTopDishesQuery, Result<IReadOnlyList<MenuItem>>>
{
    public async Task<Result<IReadOnlyList<MenuItem>>> Handle(GetTopDishesQuery request, CancellationToken cancellationToken) =>
        Result<IReadOnlyList<MenuItem>>.Success(await menu.ListTopAsync(request.Count, cancellationToken));
}

internal sealed class GetDishHandler(IDishRepository dishes) : IRequestHandler<GetDishQuery, Result<DishDto>>
{
    public async Task<Result<DishDto>> Handle(GetDishQuery request, CancellationToken cancellationToken)
    {
        var dish = await dishes.FindAsync(request.Id, cancellationToken);
        return dish is null ? DishErrors.NotFound : DishDto.From(dish);
    }
}
