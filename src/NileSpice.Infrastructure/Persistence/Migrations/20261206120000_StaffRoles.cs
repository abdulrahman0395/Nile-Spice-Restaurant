using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NileSpice.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Staff get roles of their own. Admins become owners and employees become waiters, keeping their accounts. The site
    /// adds the new roles when it starts.
    /// </summary>
    public partial class StaffRoles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            Rename(migrationBuilder, "Admin", "Owner");
            Rename(migrationBuilder, "Employee", "Waiter");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Managers, hosts and chefs go back to being employees.
            migrationBuilder.Sql("""
                UPDATE link SET RoleId = waiter.Id
                FROM AspNetUserRoles link
                JOIN AspNetRoles role ON role.Id = link.RoleId
                CROSS JOIN AspNetRoles waiter
                WHERE role.NormalizedName IN (N'MANAGER', N'HOST', N'CHEF') AND waiter.NormalizedName = N'WAITER';
                DELETE FROM AspNetRoles WHERE NormalizedName IN (N'MANAGER', N'HOST', N'CHEF');
                """);
            Rename(migrationBuilder, "Owner", "Admin");
            Rename(migrationBuilder, "Waiter", "Employee");
        }

        private static void Rename(MigrationBuilder migrationBuilder, string from, string to) =>
            migrationBuilder.Sql($"""
                UPDATE AspNetRoles SET Name = N'{to}', NormalizedName = N'{to.ToUpperInvariant()}', ConcurrencyStamp = CONVERT(nvarchar(36), NEWID())
                WHERE NormalizedName = N'{from.ToUpperInvariant()}'
                AND NOT EXISTS (SELECT 1 FROM AspNetRoles WHERE NormalizedName = N'{to.ToUpperInvariant()}');
                """);
    }
}
