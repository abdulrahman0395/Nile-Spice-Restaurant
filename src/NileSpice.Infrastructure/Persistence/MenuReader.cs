using Microsoft.EntityFrameworkCore;
using NileSpice.Application.Menu;
using NileSpice.Application.Reviews;
using NileSpice.Domain.Dishes;

namespace NileSpice.Infrastructure.Persistence;

internal sealed class MenuReader(AppDbContext db) : IMenuReader
{
    public async Task<IReadOnlyList<CourseDto>> ListCoursesAsync(CancellationToken cancellationToken) =>
        await db.Courses.AsNoTracking().OrderBy(c => c.Position).ThenBy(c => c.Id)
            .Select(c => new CourseDto(c.Id, c.Name, db.Dishes.Count(d => d.CourseId == c.Id)))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<MenuItem>> ListAsync(Guid? customerId, CancellationToken cancellationToken) =>
        ToItems(await Rows(customerId).OrderBy(r => r.Dish.Id).ToListAsync(cancellationToken));

    public async Task<IReadOnlyList<MenuItem>> ListTopAsync(int count, CancellationToken cancellationToken) =>
        ToItems(await Rows(null).OrderByDescending(r => r.Average).ThenByDescending(r => r.Count).ThenBy(r => r.Dish.Id)
            .Take(count).ToListAsync(cancellationToken));

    private IQueryable<Row> Rows(Guid? customerId) => db.Dishes.AsNoTracking().Select(dish => new Row
    {
        Dish = dish,
        Average = db.Ratings.Where(r => r.DishId == dish.Id).Average(r => (double?)r.Stars),
        Count = db.Ratings.Count(r => r.DishId == dish.Id),

        // Ratings from deleted accounts have no customer, so a visitor without an account must not match them.
        Mine = db.Ratings.Where(r => r.DishId == dish.Id && customerId != null && r.UserId == customerId)
            .Select(r => new MyRating(r.Stars, r.Comment)).FirstOrDefault()
    });

    private static List<MenuItem> ToItems(List<Row> rows) =>
        [.. rows.Select(r => new MenuItem(DishDto.From(r.Dish), new RatingSummary(r.Average ?? 0, r.Count), r.Mine))];

    private sealed class Row
    {
        public required Dish Dish { get; init; }

        public double? Average { get; init; }

        public int Count { get; init; }

        public MyRating? Mine { get; init; }
    }
}
