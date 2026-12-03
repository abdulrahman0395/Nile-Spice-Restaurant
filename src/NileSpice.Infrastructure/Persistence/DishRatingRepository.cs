using Microsoft.EntityFrameworkCore;
using NileSpice.Domain.Dishes;

namespace NileSpice.Infrastructure.Persistence;

internal sealed class DishRatingRepository(AppDbContext db) : IDishRatingRepository
{
    // One statement, so pressing two stars quickly can't clash, and a dish deleted a moment ago saves nothing.
    public async Task<bool> SaveAsync(DishRating rating, CancellationToken cancellationToken) =>
        await db.Database.ExecuteSqlAsync(
            $"""
            MERGE DishRatings WITH (HOLDLOCK) AS saved
            USING (SELECT d.Id AS DishId, u.Id AS UserId FROM Dishes d CROSS JOIN AspNetUsers u
                   WHERE d.Id = {rating.DishId} AND u.Id = {rating.UserId}) AS given
            ON saved.DishId = given.DishId AND saved.UserId = given.UserId
            WHEN MATCHED THEN UPDATE SET Stars = {rating.Stars}
            WHEN NOT MATCHED THEN INSERT (DishId, UserId, Stars) VALUES (given.DishId, given.UserId, {rating.Stars});
            """,
            cancellationToken) > 0;

    public Task RemoveAsync(int dishId, int userId, CancellationToken cancellationToken) =>
        db.DishRatings.Where(r => r.DishId == dishId && r.UserId == userId).ExecuteDeleteAsync(cancellationToken);
}
