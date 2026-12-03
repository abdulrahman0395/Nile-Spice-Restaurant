using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NileSpice.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CoursesAndRatings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Rating",
                table: "Dishes");

            migrationBuilder.AddColumn<string>(
                name: "Course",
                table: "Dishes",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Main");

            // The sample dishes go where they belong. Every other dish starts as a main dish, and an admin can move it.
            migrationBuilder.Sql("""
                UPDATE Dishes SET Course = CASE
                    WHEN Name = N'Ful medames' THEN 'Starter'
                    WHEN Name = N'Karkadeh' THEN 'Drink'
                    ELSE 'Dessert' END
                WHERE Name IN (N'Ful medames', N'Karkadeh', N'Feteer meshaltet', N'Om Ali', N'Basbousa');
                """);

            migrationBuilder.CreateTable(
                name: "DishRatings",
                columns: table => new
                {
                    DishId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    Stars = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DishRatings", x => new { x.DishId, x.UserId });
                    table.CheckConstraint("CK_DishRatings_Stars", "[Stars] BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "FK_DishRatings_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DishRatings_Dishes_DishId",
                        column: x => x.DishId,
                        principalTable: "Dishes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DishRatings_UserId",
                table: "DishRatings",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DishRatings");

            migrationBuilder.DropColumn(
                name: "Course",
                table: "Dishes");

            migrationBuilder.AddColumn<double>(
                name: "Rating",
                table: "Dishes",
                type: "float",
                nullable: false,
                defaultValue: 0.0);
        }
    }
}
