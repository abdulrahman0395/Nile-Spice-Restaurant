using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NileSpice.Infrastructure.Persistence.Migrations
{
    /// <summary>The tables and family rooms guests can book, laid out the way the restaurant starts.</summary>
    public partial class TablesAndRooms : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Places",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Kind = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Number = table.Column<int>(type: "int", nullable: false),
                    Seats = table.Column<int>(type: "int", nullable: false),
                    X = table.Column<int>(type: "int", nullable: false),
                    Y = table.Column<int>(type: "int", nullable: false),
                    RemovedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Places", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Places_Kind_Number",
                table: "Places",
                columns: new[] { "Kind", "Number" },
                unique: true,
                filter: "[RemovedAt] IS NULL");

            // Five tables for two by the windows, four for three and three for five in the hall, and two family rooms.
            migrationBuilder.InsertData(
                table: "Places",
                columns: new[] { "Kind", "Number", "Seats", "X", "Y" },
                values: new object[,]
                {
                    { "Table", 1, 2, 84, 150 },
                    { "Table", 2, 2, 208, 150 },
                    { "Table", 3, 2, 332, 150 },
                    { "Table", 4, 2, 456, 150 },
                    { "Table", 5, 2, 580, 150 },
                    { "Table", 6, 3, 96, 290 },
                    { "Table", 7, 3, 248, 290 },
                    { "Table", 8, 3, 400, 290 },
                    { "Table", 9, 3, 552, 290 },
                    { "Table", 10, 5, 121, 430 },
                    { "Table", 11, 5, 321, 430 },
                    { "Table", 12, 5, 521, 430 },
                    { "Room", 1, 8, 826, 223 },
                    { "Room", 2, 12, 806, 565 }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Places");
        }
    }
}
