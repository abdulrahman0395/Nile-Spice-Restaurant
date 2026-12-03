using NileSpice.Domain.Common;

namespace NileSpice.Domain.Dishes;

public sealed class Dish
{
    public const int MaxNameLength = 120;
    public const int MaxIngredientsLength = 500;
    public const int MaxPrice = 100_000;

    // For EF Core.
    private Dish()
    {
    }

    public int Id { get; private set; }

    public LocalizedText Name { get; private set; } = null!;

    public LocalizedText Ingredients { get; private set; } = null!;

    /// <summary>Whole Egyptian pounds.</summary>
    public int Price { get; private set; }

    public int CourseId { get; private set; }

    /// <summary>Empty when the dish has no photo.</summary>
    public string Photo { get; private set; } = null!;

    /// <summary>Factory method: the only way to make a dish, so an invalid one can't exist.</summary>
    public static Result<Dish> Create(DishDetails details)
    {
        var dish = new Dish();
        var result = dish.Update(details);
        return result.IsSuccess ? dish : Result<Dish>.Failure(result.Errors);
    }

    public Result Update(DishDetails details)
    {
        var errors = Check(details).ToList();
        if (errors.Count > 0) return Result.Failure(errors);

        Name = details.Name;
        Ingredients = details.Ingredients;
        Price = details.Price;
        CourseId = details.CourseId;
        Photo = details.Photo.Trim();
        return Result.Success();
    }

    private static IEnumerable<Error> Check(DishDetails details)
    {
        if (details.Name.English.Length == 0) yield return DishErrors.NameRequired;
        if (IsTooLong(details.Name, MaxNameLength)) yield return DishErrors.NameTooLong;
        if (details.Ingredients.English.Length == 0) yield return DishErrors.IngredientsRequired;
        if (IsTooLong(details.Ingredients, MaxIngredientsLength)) yield return DishErrors.IngredientsTooLong;
        if (details.Price is < 0 or > MaxPrice) yield return DishErrors.PriceOutOfRange;
        if (!string.IsNullOrWhiteSpace(details.Photo) && !PhotoLink.IsValid(details.Photo)) yield return DishErrors.PhotoInvalid;
    }

    private static bool IsTooLong(LocalizedText text, int max) => text.English.Length > max || text.Arabic?.Length > max;
}
