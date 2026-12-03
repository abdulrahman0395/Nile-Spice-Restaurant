using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace NileSpice.IntegrationTests;

/// <summary>A database from the old site, with plain-text passwords, before the new site ever runs.</summary>
public sealed class SiteOnOldDatabase : Site
{
    private const string LastOldMigration = "20240813230707_dateonlyBD";

    protected override bool WithDemoData => false;

    protected override bool WithAdmin => false;

    public override async Task InitializeAsync()
    {
        await using var db = OpenDatabase();
        await db.GetService<IMigrator>().MigrateAsync(LastOldMigration);
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO Products (Name, Price, Rate, Ingredients, Image) VALUES
                (N'Old dish', 40, 4.5, N'Rice', N'/img/old.jpg'), (N'Ful medames', 1, 4, N'x', N'/x.jpg'), (N'Karkadeh', 2, 4, N'x', N'/x.jpg'),
                (N'Om Ali', 3, 4, N'x', N'/x.jpg'), (N'Feteer meshaltet', 4, 4, N'x', N'/x.jpg'), (N'Basbousa', 5, 4, N'x', N'/x.jpg'), (N'Koshari', 6, 4, N'x', N'/x.jpg');
            SET IDENTITY_INSERT Roles ON;
            INSERT INTO Roles (Id, Name) VALUES (1, N'Admin'), (2, N'Employee'), (3, N'Customer'), (9, N'Other');
            SET IDENTITY_INSERT Roles OFF;
            SET IDENTITY_INSERT Users ON;
            INSERT INTO Users (Id, Name, Email, Password, Image, BirthDate, RoleId) VALUES
                (4, N'Old Admin', N'boss@example.test', N'abc', N'', '1990-01-02', 1),
                (7, N'Old Waiter', N' Waiter@example.test ', N'LEGACY:trick', N'/w.jpg', '1991-01-02', 2),
                (8, N'First', N'same@example.test', N'first-pass', N'', '1992-01-02', 3),
                (9, N'Second', N'SAME@example.test', N'second-pass', N'', '1993-01-02', 9);
            SET IDENTITY_INSERT Users OFF;
            """);
    }
}

public class OldDatabaseTests(SiteOnOldDatabase site) : IClassFixture<SiteOnOldDatabase>
{
    [Fact]
    public async Task Everything_moves_over_safely()
    {
        // Old passwords still work, even short ones.
        await site.OpenAs("boss@example.test", "abc");
        await site.OpenAs("waiter@example.test", "LEGACY:trick");
        await site.OpenAs("same@example.test", "first-pass");
        await site.OpenAs("SAME@example.test#9", "second-pass");

        var users = await site.Db(db => db.Users.OrderBy(u => u.Id).ToListAsync());
        Assert.Equal([4, 7, 8, 9], users.Select(u => u.Id));
        Assert.Equal(["boss@example.test", "Waiter@example.test", "same@example.test", "SAME@example.test#9"], users.Select(u => u.Email));
        Assert.Equal(new DateOnly(1991, 1, 2), users[1].BirthDate);
        Assert.Equal([null, "/w.jpg", null, null], users.Select(u => u.Photo));

        // Nobody knows when these accounts were made, so the date stays empty.
        Assert.All(users, u => Assert.Null(u.CreatedAt));

        // No password can be read from the database any more.
        Assert.All(users, u => Assert.True(u.PasswordHash!.Length > 60 && !u.PasswordHash.StartsWith("LEGACY:")));
        Assert.Equal(4, users.Select(u => u.SecurityStamp).Distinct().Count());

        Assert.Equal(["Admin"], await site.RolesOf("boss@example.test"));
        Assert.Equal(["Employee"], await site.RolesOf("Waiter@example.test"));
        Assert.Equal(["Customer"], await site.RolesOf("SAME@example.test#9"));

        var dishes = await site.Db(db => db.Dishes.OrderBy(d => d.Id).ToListAsync());
        var dish = dishes[0];
        Assert.Equal(("Old dish", null, 40, "/img/old.jpg"), (dish.Name.English, dish.Name.Arabic, dish.Price, dish.Photo));
        Assert.Equal(
            ["Main dishes", "Starters", "Drinks", "Desserts", "Desserts", "Desserts", "Main dishes"],
            await site.Db(db => (from d in db.Dishes join c in db.Courses on d.CourseId equals c.Id orderby d.Id select c.Name.English).ToListAsync()));
        Assert.Equal(
            ["1 Starters المقبلات", "2 Main dishes الأطباق الرئيسية", "3 Desserts الحلو", "4 Drinks المشروبات"],
            (await site.Db(db => db.Courses.OrderBy(c => c.Position).ToListAsync())).Select(c => $"{c.Position} {c.Name.English} {c.Name.Arabic}"));

        // Nobody loses anything if the last update has to be undone.
        await site.Db(async db =>
        {
            await db.GetService<IMigrator>().MigrateAsync("CoursesAndRatings");
            var courses = await db.Database.SqlQueryRaw<string>("SELECT TOP 100 Course AS Value FROM Dishes ORDER BY Id").ToListAsync();
            Assert.Equal(["Main", "Starter", "Drink", "Dessert", "Dessert", "Dessert", "Main"], courses);
            await db.GetService<IMigrator>().MigrateAsync();
            return 0;
        });

        // The old ratings came from an admin, not from customers, so none of them count.
        Assert.False(await site.Db(db => db.DishRatings.AnyAsync()));

        var tables = await site.Db(db => db.Database.SqlQueryRaw<string>("SELECT name AS Value FROM sys.tables").ToListAsync());
        Assert.DoesNotContain("Users", tables);
        Assert.DoesNotContain("Products", tables);
    }
}
