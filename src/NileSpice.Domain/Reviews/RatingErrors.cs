using NileSpice.Domain.Common;

namespace NileSpice.Domain.Reviews;

public static class RatingErrors
{
    public static readonly Error StarsOutOfRange = new("rating.range", "Stars");
    public static readonly Error CommentTooLong = new("rating.comment.too-long", "Comment");
}
