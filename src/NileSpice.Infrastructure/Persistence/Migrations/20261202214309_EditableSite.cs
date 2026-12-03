using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NileSpice.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EditableSite : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SiteParts",
                columns: table => new
                {
                    Part = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Json = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SiteParts", x => x.Part);
                });

            migrationBuilder.CreateTable(
                name: "SiteWords",
                columns: table => new
                {
                    Area = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Key = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Language = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Text = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SiteWords", x => new { x.Area, x.Key, x.Language });
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SiteParts");

            migrationBuilder.DropTable(
                name: "SiteWords");
        }
    }
}
