using Microsoft.EntityFrameworkCore;
using NileSpice.Domain.Reviews;

namespace NileSpice.Infrastructure.Persistence;

internal sealed class RatingRepository(AppDbContext db) : IRatingRepository
{
    // One statement, so pressing Save twice quickly can't clash, and a dish deleted a moment ago saves nothing.
    // INTERSECT counts two missing dishes as the same, which is how the rating of the restaurant is found.
    public async Task<bool> SaveAsync(Rating rating, CancellationToken cancellationToken) =>
        await db.Database.ExecuteSqlAsync(
            $"""
            MERGE Ratings WITH (HOLDLOCK) AS saved
            USING (SELECT CAST({rating.DishId} AS int) AS DishId, u.Id AS UserId FROM AspNetUsers u WHERE u.Id = {rating.UserId}
                   AND ({rating.DishId} IS NULL OR EXISTS (SELECT 1 FROM Dishes d WHERE d.Id = {rating.DishId}))) AS given
            ON saved.UserId = given.UserId AND EXISTS (SELECT saved.DishId INTERSECT SELECT given.DishId)
            WHEN MATCHED THEN UPDATE SET Stars = {rating.Stars}, Comment = {rating.Comment}, At = {rating.At}
            WHEN NOT MATCHED THEN INSERT (DishId, UserId, Stars, Comment, At) VALUES (given.DishId, given.UserId, {rating.Stars}, {rating.Comment}, {rating.At});
            """,
            cancellationToken) > 0;

    public Task RemoveAsync(int? dishId, Guid customerId, CancellationToken cancellationToken) =>
        db.Ratings.Where(r => r.DishId == dishId && r.UserId == customerId).ExecuteDeleteAsync(cancellationToken);
}
