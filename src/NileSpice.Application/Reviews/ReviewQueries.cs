using NileSpice.Application.Abstractions.Identity;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Application.Dashboard;
using NileSpice.Domain.Common;
using NileSpice.Domain.Dishes;
using NileSpice.Domain.Users;

namespace NileSpice.Application.Reviews;

/// <summary>The ratings of a dish, or of the restaurant when there is no dish. Anyone can read them.</summary>
public sealed record GetReviewsQuery(int? DishId, int Page = 1, int PageSize = GetReviewsQuery.FullPage, bool OnlyWithComment = false) : IQuery<ReviewPage>
{
    public const int FullPage = 20;
}

internal sealed class GetReviewsHandler(IReviewReader reviews, ICurrentUser me) : IRequestHandler<GetReviewsQuery, Result<ReviewPage>>
{
    public async Task<Result<ReviewPage>> Handle(GetReviewsQuery request, CancellationToken cancellationToken)
    {
        var customerId = me.IsInRole(Roles.Customer) ? me.Id : null;
        var about = await reviews.FindAsync(request.DishId, customerId, cancellationToken);
        if (about is null) return DishErrors.NotFound;

        var list = await reviews.ListAsync(
            request.DishId, request.OnlyWithComment, customerId, Paging.Number(request.Page), request.PageSize, cancellationToken);
        return new ReviewPage(about, list);
    }
}
