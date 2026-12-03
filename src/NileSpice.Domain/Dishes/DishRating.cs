using NileSpice.Domain.Common;

namespace NileSpice.Domain.Dishes;

/// <summary>One customer's stars for one dish. Rating the dish again replaces them.</summary>
public sealed class DishRating
{
    public const int MinStars = 1;
    public const int MaxStars = 5;

    // For EF Core.
    private DishRating()
    {
    }

    public int DishId { get; private set; }

    public int UserId { get; private set; }

    public int Stars { get; private set; }

    public static Result<DishRating> Create(int dishId, int userId, int stars) =>
        stars is < MinStars or > MaxStars
            ? DishErrors.RatingOutOfRange
            : new DishRating { DishId = dishId, UserId = userId, Stars = stars };
}
