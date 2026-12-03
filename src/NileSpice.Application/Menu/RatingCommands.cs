using NileSpice.Application.Abstractions;
using NileSpice.Application.Abstractions.Identity;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Application.Messaging;
using NileSpice.Domain.Activities;
using NileSpice.Domain.Common;
using NileSpice.Domain.Dishes;
using NileSpice.Domain.Users;

namespace NileSpice.Application.Menu;

// Only customers rate dishes. The people who run the restaurant can't rate their own food.
[RequireSignIn(Roles.Customer)]
public sealed record RateDishCommand(int DishId, int Stars) : ICommand<MenuItem>, ITracked
{
    public TrackedAction Describe(Result result) => new(
        ActivityKind.RateDish,
        Subject: result is Result<MenuItem> { IsSuccess: true } rated ? $"{rated.Value.Dish.Name.English} {Stars}/{DishRating.MaxStars}" : null);
}

[RequireSignIn(Roles.Customer)]
public sealed record RemoveRatingCommand(int DishId) : ICommand<MenuItem>, ITracked
{
    public TrackedAction Describe(Result result) => new(
        ActivityKind.RemoveRating,
        Subject: result is Result<MenuItem> { IsSuccess: true } removed ? removed.Value.Dish.Name.English : null);
}

internal sealed class RateDishHandler(IDishRatingRepository ratings, IMenuReader menu, ICurrentUser currentUser)
    : IRequestHandler<RateDishCommand, Result<MenuItem>>
{
    public async Task<Result<MenuItem>> Handle(RateDishCommand request, CancellationToken cancellationToken)
    {
        var customerId = currentUser.Id!.Value;
        var rating = DishRating.Create(request.DishId, customerId, request.Stars);
        if (rating.IsFailure) return Result<MenuItem>.Failure(rating.Errors);
        if (!await ratings.SaveAsync(rating.Value, cancellationToken)) return DishErrors.NotFound;

        var item = await menu.FindAsync(request.DishId, customerId, cancellationToken);
        return item is null ? DishErrors.NotFound : item;
    }
}

internal sealed class RemoveRatingHandler(IDishRatingRepository ratings, IMenuReader menu, ICurrentUser currentUser)
    : IRequestHandler<RemoveRatingCommand, Result<MenuItem>>
{
    public async Task<Result<MenuItem>> Handle(RemoveRatingCommand request, CancellationToken cancellationToken)
    {
        var customerId = currentUser.Id!.Value;
        await ratings.RemoveAsync(request.DishId, customerId, cancellationToken);

        var item = await menu.FindAsync(request.DishId, customerId, cancellationToken);
        return item is null ? DishErrors.NotFound : item;
    }
}
