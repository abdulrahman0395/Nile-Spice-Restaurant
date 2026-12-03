using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NileSpice.Infrastructure.Persistence.Migrations
{
    /// <summary>A comment is saved together with its stars now, so the history calls both a rating.</summary>
    public partial class CommentsAreRatings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE [Activities] SET [Kind] = 'RateDish' WHERE [Kind] = 'CommentOnDish';");
            migrationBuilder.Sql("UPDATE [Activities] SET [Kind] = 'RateRestaurant' WHERE [Kind] = 'CommentOnRestaurant';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
