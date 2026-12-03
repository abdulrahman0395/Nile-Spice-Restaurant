namespace NileSpice.Domain.Dishes;

/// <summary>Repository pattern: the domain asks for dishes without knowing where they are stored.</summary>
public interface IDishRepository
{
    Task<Dish?> FindAsync(int id, CancellationToken cancellationToken);

    Task<int> CountAsync(CancellationToken cancellationToken);

    void Add(Dish dish);

    void Remove(Dish dish);
}
