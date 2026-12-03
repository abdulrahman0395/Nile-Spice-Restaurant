namespace NileSpice.Domain.Dishes;

public interface IDishRatingRepository
{
    /// <summary>Saves the stars over this customer's earlier ones. False when the dish or the account no longer exists.</summary>
    Task<bool> SaveAsync(DishRating rating, CancellationToken cancellationToken);

    Task RemoveAsync(int dishId, int userId, CancellationToken cancellationToken);
}
