using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NileSpice.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AdminCourses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Courses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Position = table.Column<int>(type: "int", nullable: false),
                    NameAr = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    Name = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Courses", x => x.Id);
                });

            // The four courses the menu had until now, in the same order.
            migrationBuilder.Sql("""
                INSERT INTO [Courses] ([Name], [NameAr], [Position]) VALUES
                (N'Starters', N'المقبلات', 1),
                (N'Main dishes', N'الأطباق الرئيسية', 2),
                (N'Desserts', N'الحلو', 3),
                (N'Drinks', N'المشروبات', 4);
                """);

            migrationBuilder.AddColumn<int>(
                name: "CourseId",
                table: "Dishes",
                type: "int",
                nullable: true);

            // Every dish stays in the course it was in.
            migrationBuilder.Sql("""
                UPDATE d SET [CourseId] = c.[Id]
                FROM [Dishes] AS d
                INNER JOIN [Courses] AS c ON c.[Name] = CASE d.[Course]
                    WHEN N'Starter' THEN N'Starters'
                    WHEN N'Dessert' THEN N'Desserts'
                    WHEN N'Drink' THEN N'Drinks'
                    ELSE N'Main dishes' END;
                """);

            migrationBuilder.AlterColumn<int>(
                name: "CourseId",
                table: "Dishes",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.DropColumn(
                name: "Course",
                table: "Dishes");

            migrationBuilder.CreateIndex(
                name: "IX_Dishes_CourseId",
                table: "Dishes",
                column: "CourseId");

            migrationBuilder.AddForeignKey(
                name: "FK_Dishes_Courses_CourseId",
                table: "Dishes",
                column: "CourseId",
                principalTable: "Courses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Dishes_Courses_CourseId",
                table: "Dishes");

            migrationBuilder.DropIndex(
                name: "IX_Dishes_CourseId",
                table: "Dishes");

            migrationBuilder.AddColumn<string>(
                name: "Course",
                table: "Dishes",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Main");

            migrationBuilder.Sql("""
                UPDATE d SET [Course] = CASE c.[Name]
                    WHEN N'Starters' THEN N'Starter'
                    WHEN N'Desserts' THEN N'Dessert'
                    WHEN N'Drinks' THEN N'Drink'
                    ELSE N'Main' END
                FROM [Dishes] AS d
                INNER JOIN [Courses] AS c ON c.[Id] = d.[CourseId];
                """);

            migrationBuilder.DropColumn(
                name: "CourseId",
                table: "Dishes");

            migrationBuilder.DropTable(
                name: "Courses");
        }
    }
}
