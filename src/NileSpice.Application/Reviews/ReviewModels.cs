using NileSpice.Application.Dashboard;
using NileSpice.Application.Menu;

namespace NileSpice.Application.Reviews;

public sealed record RatingSummary(double Average, int Count);

/// <summary>What the customer looking at the page said.</summary>
public sealed record MyRating(int Stars, string? Comment);

/// <summary>What customers think of a dish, or of the restaurant when there is no dish.</summary>
public sealed record Opinion(DishDto? Dish, RatingSummary Rating, MyRating? Mine);

/// <summary>One customer's rating. <see cref="Author"/> is their first name, or null once the account is deleted.</summary>
public sealed record ReviewDto(string? Author, bool IsMine, int Stars, string? Comment, DateTimeOffset? At);

public sealed record ReviewPage(Opinion About, PagedList<ReviewDto> List);

/// <summary>Reads what customers said. Without a dish, it's about the restaurant. Changes go through the repository instead.</summary>
public interface IReviewReader
{
    /// <summary>Null when there is no such dish.</summary>
    Task<Opinion?> FindAsync(int? dishId, Guid? customerId, CancellationToken cancellationToken);

    /// <summary>The reader's own first, then the newest. Nothing is ever left out because of what it says.</summary>
    Task<PagedList<ReviewDto>> ListAsync(int? dishId, bool onlyWithComment, Guid? customerId, int page, int pageSize, CancellationToken cancellationToken);
}
