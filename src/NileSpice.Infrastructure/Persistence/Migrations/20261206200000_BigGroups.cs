using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NileSpice.Infrastructure.Persistence.Migrations
{
    /// <summary>A booking can be for as many people as the family rooms seat together, so the database no longer stops at 20.</summary>
    public partial class BigGroups : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Bookings_Guests",
                table: "Bookings");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Bookings_Guests",
                table: "Bookings",
                sql: "[Guests] >= 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Bookings_Guests",
                table: "Bookings");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Bookings_Guests",
                table: "Bookings",
                sql: "[Guests] BETWEEN 1 AND 20");
        }
    }
}
