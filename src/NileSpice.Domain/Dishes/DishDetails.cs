using NileSpice.Domain.Common;

namespace NileSpice.Domain.Dishes;

public sealed record DishDetails(LocalizedText Name, LocalizedText Ingredients, int Price, int CourseId, string Photo);
