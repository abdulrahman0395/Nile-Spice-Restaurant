using NileSpice.Domain.Common;

namespace NileSpice.Domain.Dishes;

public static class DishErrors
{
    public static readonly Error NameRequired = new("dish.name.required", "Name");
    public static readonly Error NameTooLong = new("dish.name.too-long", "Name");
    public static readonly Error IngredientsRequired = new("dish.ingredients.required", "Ingredients");
    public static readonly Error IngredientsTooLong = new("dish.ingredients.too-long", "Ingredients");
    public static readonly Error PriceOutOfRange = new("dish.price.range", "Price");
    public static readonly Error PriceLocked = new("dish.price.locked", "Price");
    public static readonly Error CourseInvalid = new("dish.course.invalid", "CourseId");
    public static readonly Error PhotoInvalid = new("photo.invalid", "Photo");
    public static readonly Error PhotoElsewhere = new("dish.photo.elsewhere", "Photo");
    public static readonly Error NotFound = Error.NotFound("dish.not-found");
}
