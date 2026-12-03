using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using NileSpice.Application.Menu;
using NileSpice.Domain.Common;
using NileSpice.Domain.Dishes;

namespace NileSpice.Web.Models;

public sealed class DishForm : IPhotoForm
{
    [Required(ErrorMessage = "Enter the dish name in English")]
    [StringLength(Dish.MaxNameLength, ErrorMessage = "Use at most {1} characters")]
    public string NameEn { get; set; } = "";

    [StringLength(Dish.MaxNameLength, ErrorMessage = "Use at most {1} characters")]
    public string? NameAr { get; set; }

    [Required(ErrorMessage = "Enter the ingredients in English")]
    [StringLength(Dish.MaxIngredientsLength, ErrorMessage = "Use at most {1} characters")]
    public string IngredientsEn { get; set; } = "";

    [StringLength(Dish.MaxIngredientsLength, ErrorMessage = "Use at most {1} characters")]
    public string? IngredientsAr { get; set; }

    [Required(ErrorMessage = "Enter the price")]
    [Range(0, Dish.MaxPrice, ErrorMessage = "Enter a price from {1} to {2}")]
    public int? Price { get; set; }

    [Required(ErrorMessage = "Choose a course")]
    public int? CourseId { get; set; }

    public IFormFile? PhotoFile { get; set; }

    public string? Photo { get; set; }

    public bool TakesLink => true;

    public bool NeedsPhoto => true;

    /// <summary>What to choose from.</summary>
    [BindNever]
    [ValidateNever]
    public IReadOnlyList<CourseDto> Courses { get; set; } = [];

    public DishDetails ToDetails() => new(
        new LocalizedText(NameEn, NameAr),
        new LocalizedText(IngredientsEn, IngredientsAr),
        Price!.Value,
        CourseId!.Value,
        Photo ?? "");

    public static DishForm From(DishDto dish) => new()
    {
        NameEn = dish.Name.English,
        NameAr = dish.Name.Arabic,
        IngredientsEn = dish.Ingredients.English,
        IngredientsAr = dish.Ingredients.Arabic,
        Price = dish.Price,
        CourseId = dish.CourseId,
        Photo = dish.Photo
    };
}
