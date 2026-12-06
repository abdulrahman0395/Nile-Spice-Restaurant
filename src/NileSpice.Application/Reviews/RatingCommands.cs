using NileSpice.Application.Abstractions;
using NileSpice.Application.Abstractions.Identity;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Application.Messaging;
using NileSpice.Domain.Activities;
using NileSpice.Domain.Common;
using NileSpice.Domain.Dishes;
using NileSpice.Domain.Reviews;
using NileSpice.Domain.Users;

namespace NileSpice.Application.Reviews;

// Only customers rate, each thing once, and they can change only their own. The people who run the restaurant can't add, change or remove a rating.
// Without a dish, these are about the restaurant.
[RequireSignIn(Roles.Customer)]
public sealed record RateCommand(int? DishId, int Stars, string? Comment) : ICommand<Opinion>, ITracked
{
    public TrackedAction Describe(Result result) => new(
        DishId is null ? ActivityKind.RateRestaurant : ActivityKind.RateDish,
        Subject: result.IsSuccess ? $"{result.DishName()} {Stars}/{Rating.MaxStars}" : null);
}

[RequireSignIn(Roles.Customer)]
public sealed record RemoveRatingCommand(int? DishId) : ICommand<Opinion>, ITracked
{
    public TrackedAction Describe(Result result) =>
        new(DishId is null ? ActivityKind.RemoveRestaurantRating : ActivityKind.RemoveRating, Subject: result.DishName());
}

internal static class OpinionResult
{
    public static string? DishName(this Result result) => result is Result<Opinion> { IsSuccess: true } opinion ? opinion.Value.Dish?.Name.English : null;

    public static async Task<Result<Opinion>> ReadAsync(this IReviewReader reviews, int? dishId, Guid customerId, CancellationToken cancellationToken)
    {
        var opinion = await reviews.FindAsync(dishId, customerId, cancellationToken);
        return opinion is null ? DishErrors.NotFound : opinion;
    }
}

internal sealed class RateHandler(IRatingRepository ratings, IReviewReader reviews, ICurrentUser me, TimeProvider clock)
    : IRequestHandler<RateCommand, Result<Opinion>>
{
    public async Task<Result<Opinion>> Handle(RateCommand request, CancellationToken cancellationToken)
    {
        var customerId = me.Id!.Value;
        var rating = Rating.Create(request.DishId, customerId, request.Stars, request.Comment, clock.GetUtcNow());
        if (rating.IsFailure) return Result<Opinion>.Failure(rating.Errors);
        if (!await ratings.SaveAsync(rating.Value, cancellationToken)) return DishErrors.NotFound;

        return await reviews.ReadAsync(request.DishId, customerId, cancellationToken);
    }
}

internal sealed class RemoveRatingHandler(IRatingRepository ratings, IReviewReader reviews, ICurrentUser me)
    : IRequestHandler<RemoveRatingCommand, Result<Opinion>>
{
    public async Task<Result<Opinion>> Handle(RemoveRatingCommand request, CancellationToken cancellationToken)
    {
        var customerId = me.Id!.Value;
        await ratings.RemoveAsync(request.DishId, customerId, cancellationToken);
        return await reviews.ReadAsync(request.DishId, customerId, cancellationToken);
    }
}
