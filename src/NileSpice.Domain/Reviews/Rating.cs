using NileSpice.Domain.Common;

namespace NileSpice.Domain.Reviews;

/// <summary>
/// One customer's stars, with a comment if they like, for a dish or for the restaurant itself. Rating again replaces both.
/// Only the customer can take it back. It goes with its dish, but stays when the account is deleted.
/// </summary>
public sealed class Rating
{
    public const int MinStars = 1;
    public const int MaxStars = 5;
    public const int MaxCommentLength = 500;

    // For EF Core.
    private Rating()
    {
    }

    public int Id { get; private set; }

    /// <summary>Null when it's about the restaurant.</summary>
    public int? DishId { get; private set; }

    /// <summary>Null once the account is deleted.</summary>
    public int? UserId { get; private set; }

    public int Stars { get; private set; }

    public string? Comment { get; private set; }

    /// <summary>When it last changed. Null for ratings from before this was recorded.</summary>
    public DateTimeOffset? At { get; private set; }

    public static Result<Rating> Create(int? dishId, int userId, int stars, string? comment, DateTimeOffset at)
    {
        var clean = Clean(comment);
        List<Error> errors = [];
        if (stars is < MinStars or > MaxStars) errors.Add(RatingErrors.StarsOutOfRange);
        if (clean?.Length > MaxCommentLength) errors.Add(RatingErrors.CommentTooLong);
        if (errors.Count > 0) return Result<Rating>.Failure(errors);

        return new Rating { DishId = dishId, UserId = userId, Stars = stars, Comment = clean, At = at };
    }

    private static string? Clean(string? comment)
    {
        // Browsers send two characters for a new line. Long gaps between lines would push other comments away.
        var lines = (comment ?? "").ReplaceLineEndings("\n").Split('\n').Select(line => line.Trim());
        var clean = string.Join('\n', lines).Trim();
        while (clean.Contains("\n\n\n")) clean = clean.Replace("\n\n\n", "\n\n");
        return clean.Length == 0 ? null : clean;
    }
}
