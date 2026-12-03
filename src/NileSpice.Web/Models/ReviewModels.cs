using NileSpice.Application.Menu;
using NileSpice.Application.Reviews;
using NileSpice.Domain.Common;

namespace NileSpice.Web.Models;

/// <summary>
/// The stars of a dish or of the restaurant, and what this customer gave. The form to rate it goes to <see cref="Path"/>, and then
/// <see cref="Back"/> opens. <see cref="ReviewsLink"/> is null on the page that already shows the reviews.
/// </summary>
public sealed record RateBox(string Name, string Path, string Back, string? ReviewsLink, RatingSummary Rating, MyRating? Mine)
{
    public const string Restaurant = "/reviews";

    public static string ReviewsOf(int dishId) => $"/menu/{dishId}/reviews";

    public static RateBox OnMenu(DishDto dish, RatingSummary rating, MyRating? mine, Language language) =>
        new(dish.Name.In(language), $"/menu/{dish.Id}", $"/menu#dish-{dish.Id}", ReviewsOf(dish.Id), rating, mine);

    public static RateBox OnDishPage(DishDto dish, Opinion about, Language language) =>
        new(dish.Name.In(language), $"/menu/{dish.Id}", ReviewsOf(dish.Id), null, about.Rating, about.Mine);

    public static RateBox OnReviewsPage(Opinion about, string restaurantName) =>
        new(restaurantName, Restaurant, Restaurant, null, about.Rating, about.Mine);
}

/// <summary>Reviews with the form to add or change your own. In the card on the menu there is only room for the newest.</summary>
public sealed record ReviewSection(ReviewPage Reviews, RateBox Box, bool IsInCard = false)
{
    public const int CardCount = 4;
}

public sealed record HomePage(IReadOnlyList<MenuItem> Dishes, ReviewPage Guests)
{
    public const int CommentCount = 3;
}
