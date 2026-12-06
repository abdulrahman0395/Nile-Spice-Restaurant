using Microsoft.EntityFrameworkCore;
using NileSpice.Application.Dashboard;
using NileSpice.Application.Menu;
using NileSpice.Application.Reviews;
using NileSpice.Domain.Users;

namespace NileSpice.Infrastructure.Persistence;

internal sealed class ReviewReader(AppDbContext db) : IReviewReader
{
    public async Task<Opinion?> FindAsync(int? dishId, Guid? customerId, CancellationToken cancellationToken)
    {
        var dish = dishId is null ? null : await db.Dishes.AsNoTracking().SingleOrDefaultAsync(d => d.Id == dishId, cancellationToken);
        if (dishId is not null && dish is null) return null;

        var ratings = db.Ratings.Where(r => r.DishId == dishId);
        var count = await ratings.CountAsync(cancellationToken);
        var average = await ratings.AverageAsync(r => (double?)r.Stars, cancellationToken);

        // Ratings from deleted accounts have no customer, so a visitor without an account must not match them.
        var mine = customerId is null
            ? null
            : await ratings.Where(r => r.UserId == customerId).Select(r => new MyRating(r.Stars, r.Comment)).SingleOrDefaultAsync(cancellationToken);
        return new Opinion(dish is null ? null : DishDto.From(dish), new RatingSummary(average ?? 0, count), mine);
    }

    public async Task<PagedList<ReviewDto>> ListAsync(
        int? dishId, bool onlyWithComment, Guid? customerId, int page, int pageSize, CancellationToken cancellationToken)
    {
        var ratings = db.Ratings.Where(r => r.DishId == dishId && (!onlyWithComment || r.Comment != null));
        var total = await ratings.CountAsync(cancellationToken);
        page = Math.Min(page, PagedList<ReviewDto>.CountPages(total, pageSize));

        // Ratings from deleted accounts have no customer either, so the first check keeps them in their place for visitors.
        var found = await ratings.OrderByDescending(r => customerId != null && r.UserId == customerId)
            .ThenByDescending(r => r.At).ThenByDescending(r => r.Id).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(r => new { r.UserId, r.Stars, r.Comment, r.At, Name = db.Users.Where(u => u.Id == r.UserId).Select(u => u.FullName).FirstOrDefault() })
            .ToListAsync(cancellationToken);
        var reviews = found.Select(r => new ReviewDto(
            r.Name is null ? null : PersonName.First(r.Name), customerId is not null && r.UserId == customerId, r.Stars, r.Comment, r.At));
        return new PagedList<ReviewDto>([.. reviews], page, pageSize, total);
    }
}
