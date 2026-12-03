using NileSpice.Domain.Common;
using NileSpice.Domain.Dishes;

namespace NileSpice.Application.Menu;

public sealed record DishDto(int Id, LocalizedText Name, LocalizedText Ingredients, int Price, int CourseId, string Photo)
{
    public static DishDto From(Dish dish) => new(dish.Id, dish.Name, dish.Ingredients, dish.Price, dish.CourseId, dish.Photo);
}

public sealed record RatingSummary(double Average, int Count);

/// <summary>A dish with what customers think of it. <c>MyStars</c> is what the customer looking at the menu gave it.</summary>
public sealed record MenuItem(DishDto Dish, RatingSummary Rating, int? MyStars);

public sealed record CourseDto(int Id, LocalizedText Name, int DishCount);

public sealed record MenuCourse(CourseDto Course, IReadOnlyList<MenuItem> Dishes);
