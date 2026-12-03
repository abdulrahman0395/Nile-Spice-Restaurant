using Microsoft.EntityFrameworkCore;
using NileSpice.Application.Menu;
using NileSpice.Domain.Dishes;

namespace NileSpice.Infrastructure.Persistence;

internal sealed class MenuReader(AppDbContext db) : IMenuReader
{
    public async Task<IReadOnlyList<CourseDto>> ListCoursesAsync(CancellationToken cancellationToken) =>
        await db.Courses.AsNoTracking().OrderBy(c => c.Position).ThenBy(c => c.Id)
            .Select(c => new CourseDto(c.Id, c.Name, db.Dishes.Count(d => d.CourseId == c.Id)))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<MenuItem>> ListAsync(int? customerId, CancellationToken cancellationToken) =>
        ToItems(await Rows(customerId).OrderBy(r => r.Dish.Id).ToListAsync(cancellationToken));

    public async Task<IReadOnlyList<MenuItem>> ListTopAsync(int count, CancellationToken cancellationToken) =>
        ToItems(await Rows(null).OrderByDescending(r => r.Average).ThenByDescending(r => r.Count).ThenBy(r => r.Dish.Id)
            .Take(count).ToListAsync(cancellationToken));

    public async Task<MenuItem?> FindAsync(int dishId, int? customerId, CancellationToken cancellationToken) =>
        ToItems(await Rows(customerId).Where(r => r.Dish.Id == dishId).ToListAsync(cancellationToken)).SingleOrDefault();

    private IQueryable<Row> Rows(int? customerId) => db.Dishes.AsNoTracking().Select(dish => new Row
    {
        Dish = dish,
        Average = db.DishRatings.Where(r => r.DishId == dish.Id).Average(r => (double?)r.Stars),
        Count = db.DishRatings.Count(r => r.DishId == dish.Id),
        MyStars = db.DishRatings.Where(r => r.DishId == dish.Id && r.UserId == customerId).Select(r => (int?)r.Stars).FirstOrDefault()
    });

    private static List<MenuItem> ToItems(List<Row> rows) =>
        [.. rows.Select(r => new MenuItem(DishDto.From(r.Dish), new RatingSummary(r.Average ?? 0, r.Count), r.MyStars))];

    private sealed class Row
    {
        public required Dish Dish { get; init; }

        public double? Average { get; init; }

        public int Count { get; init; }

        public int? MyStars { get; init; }
    }
}
