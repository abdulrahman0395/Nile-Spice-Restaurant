namespace NileSpice.Domain.Reviews;

/// <summary>Customers change their own rating here. Nobody else can, admins included. Without a dish, it's about the restaurant.</summary>
public interface IRatingRepository
{
    /// <summary>Saves it over this customer's earlier one. False when the dish or the account no longer exists.</summary>
    Task<bool> SaveAsync(Rating rating, CancellationToken cancellationToken);

    Task RemoveAsync(int? dishId, Guid customerId, CancellationToken cancellationToken);
}
