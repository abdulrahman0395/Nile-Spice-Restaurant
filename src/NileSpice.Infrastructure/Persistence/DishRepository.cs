using Microsoft.EntityFrameworkCore;
using NileSpice.Domain.Dishes;

namespace NileSpice.Infrastructure.Persistence;

internal sealed class DishRepository(AppDbContext db) : IDishRepository
{
    public Task<Dish?> FindAsync(int id, CancellationToken cancellationToken) =>
        db.Dishes.SingleOrDefaultAsync(d => d.Id == id, cancellationToken);

    public Task<int> CountAsync(CancellationToken cancellationToken) => db.Dishes.CountAsync(cancellationToken);

    public void Add(Dish dish) => db.Dishes.Add(dish);

    public void Remove(Dish dish) => db.Dishes.Remove(dish);
}
