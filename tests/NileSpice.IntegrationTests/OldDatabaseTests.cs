using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NileSpice.Domain.Activities;
using NileSpice.Domain.Bookings;
using NileSpice.Domain.Common;
using NileSpice.Infrastructure.Persistence;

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

        // Each account has a Guid now, and they sort in the order of the old numbers.
        var users = await site.Db(db => db.Users.OrderBy(u => u.Id).ToListAsync());
        Assert.Equal(4, users.Select(u => u.Id).Distinct().Count());
        Assert.DoesNotContain(Guid.Empty, users.Select(u => u.Id));
        Assert.Equal(["boss@example.test", "Waiter@example.test", "same@example.test", "SAME@example.test#9"], users.Select(u => u.Email));
        Assert.Equal(new DateOnly(1991, 1, 2), users[1].BirthDate);
        Assert.Equal([null, "/w.jpg", null, null], users.Select(u => u.Photo));

        // Nobody knows when these accounts were made, so the date stays empty.
        Assert.All(users, u => Assert.Null(u.CreatedAt));

        // No password can be read from the database any more.
        Assert.All(users, u => Assert.True(u.PasswordHash!.Length > 60 && !u.PasswordHash.StartsWith("LEGACY:")));
        Assert.Equal(4, users.Select(u => u.SecurityStamp).Distinct().Count());

        // Admins became owners and employees became waiters.
        Assert.Equal(["Owner"], await site.RolesOf("boss@example.test"));
        Assert.Equal(["Waiter"], await site.RolesOf("Waiter@example.test"));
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
        Assert.False(await site.Db(db => db.Ratings.AnyAsync()));

        // The ones from customers do, from before there were comments too.
        await site.Db(async db =>
        {
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync("EditableSite");
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO DishRatings (DishId, UserId, Stars)
                SELECT {dish.Id}, Id, IIF(Email = 'same@example.test', 4, 2) FROM AspNetUsers WHERE Email IN ('same@example.test', 'SAME@example.test#9')
                """);
            await migrator.MigrateAsync();
            var same = await db.Users.AsNoTracking().Where(u => u.Email == "same@example.test").Select(u => u.Id).SingleAsync();
            var second = await db.Users.AsNoTracking().Where(u => u.Email == "SAME@example.test#9").Select(u => u.Id).SingleAsync();
            var kept = await db.Ratings.OrderBy(r => r.UserId).ToListAsync();
            Assert.Equal([(dish.Id, same, 4, null, null), (dish.Id, second, 2, null, null)], kept.Select(r => (r.DishId, r.UserId, r.Stars, r.Comment, r.At)));

            await db.Database.ExecuteSqlRawAsync("INSERT INTO Ratings (DishId, UserId, Stars) SELECT NULL, Id, 5 FROM AspNetUsers WHERE Email = 'same@example.test'");
            await migrator.MigrateAsync("EditableSite");
            Assert.Equal([4, 2], await db.Database.SqlQueryRaw<int>("SELECT TOP 10 Stars AS Value FROM DishRatings ORDER BY UserId").ToListAsync());
            await migrator.MigrateAsync();

            // A comment used to have its own line in the history.
            await migrator.MigrateAsync("Reviews");
            await db.Database.ExecuteSqlRawAsync("UPDATE TOP (1) Activities SET Kind = 'CommentOnDish' WHERE Kind = 'SignIn'");
            await migrator.MigrateAsync();
            Assert.Equal(1, await db.Activities.CountAsync(a => a.Kind == ActivityKind.RateDish));

            // Accounts could share a mobile number before people signed in with it. The oldest account keeps it.
            await migrator.MigrateAsync("CommentsAreRatings");
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE AspNetUsers SET PhoneNumber = IIF(Email = 'Waiter@example.test', '+201000000002', '+201000000001'), PhoneNumberConfirmed = 1");
            await migrator.MigrateAsync();
            var phones = await db.Users.AsNoTracking().OrderBy(u => u.Id).Select(u => new { u.PhoneNumber, u.PhoneNumberConfirmed }).ToListAsync();
            Assert.Equal(
                [("+201000000001", true), ("+201000000002", true), (null, false), (null, false)],
                phones.Select(p => (p.PhoneNumber, p.PhoneNumberConfirmed)));

            // And the update can be undone.
            await migrator.MigrateAsync("CommentsAreRatings");
            await migrator.MigrateAsync();

            // The restaurant gets its tables and family rooms, and they can be taken away again.
            var floor = await db.Places.AsNoTracking().ToListAsync();
            Assert.Equal(
                [(PlaceKind.Table, 2, 5), (PlaceKind.Table, 3, 4), (PlaceKind.Table, 5, 3), (PlaceKind.Room, 8, 1), (PlaceKind.Room, 12, 1)],
                floor.GroupBy(p => (p.Kind, p.Seats)).Select(g => (g.Key.Kind, g.Key.Seats, g.Count())));
            Assert.Equal([.. Enumerable.Range(1, 12), 1, 2], floor.Select(p => p.Number));
            Assert.All(floor, p => Assert.Equal((p.X, p.Y), FloorPlan.Keep(p.Shape, p.X, p.Y)));
            Assert.DoesNotContain(floor, a => floor.Exists(b => b != a && PlaceShape.Overlap(a.Shape, a.X, a.Y, b.Shape, b.X, b.Y)));
            // Bookings lose the time their guests came in, then come off before the floor they sit on.
            Assert.Contains("ArrivedAt", await ColumnsOf(db, "Bookings"));
            await migrator.MigrateAsync("Bookings");
            Assert.DoesNotContain("ArrivedAt", await ColumnsOf(db, "Bookings"));
            Assert.Contains("BookingPlaces", await TablesIn(db));
            await migrator.MigrateAsync("TablesAndRooms");
            var withoutBookings = await TablesIn(db);
            Assert.Contains("Places", withoutBookings);
            Assert.DoesNotContain("Bookings", withoutBookings);
            Assert.DoesNotContain("BookingPlaces", withoutBookings);
            await migrator.MigrateAsync("UniquePhoneNumbers");
            Assert.DoesNotContain("Places", await TablesIn(db));
            await migrator.MigrateAsync();
            return 0;
        });

        string[] emails = ["boss@example.test", "Waiter@example.test", "same@example.test", "SAME@example.test#9"];
        Assert.Equal(emails, await site.Db(db => db.Users.OrderBy(u => u.Id).Select(u => u.Email!).ToListAsync()));

        // What points at an account follows it to the Guid and back, and the history of a deleted account stays together.
        await site.Db(async db =>
        {
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync("BigGroups");
            await db.Database.ExecuteSqlRawAsync("""
                DECLARE @waiter int = (SELECT Id FROM AspNetUsers WHERE Email = 'Waiter@example.test');
                INSERT INTO Activities (At, Kind, Succeeded, Subject, UserId) VALUES
                    (SYSDATETIMEOFFSET(), 'SignIn', 1, 'moved', @waiter), (SYSDATETIMEOFFSET(), 'SignIn', 1, 'moved', 99),
                    (SYSDATETIMEOFFSET(), 'SignIn', 1, 'moved', 99);
                INSERT INTO Bookings (Code, UserId, StartsAt, EndsAt, Guests, CreatedAt)
                VALUES ('MOVEDBKG', @waiter, '2030-01-01T18:00:00+02:00', '2030-01-01T20:00:00+02:00', 2, SYSDATETIMEOFFSET());
                """);

            await migrator.MigrateAsync();
            var waiter = await db.Users.AsNoTracking().Where(u => u.Email == "Waiter@example.test").Select(u => u.Id).SingleAsync();
            var history = await db.Activities.AsNoTracking().Where(a => a.Subject == "moved").OrderBy(a => a.Id).Select(a => a.UserId).ToListAsync();
            var gone = history[1];
            Assert.Equal([waiter, gone, gone], history);
            Assert.NotNull(gone);
            Assert.False(await db.Users.AnyAsync(u => u.Id == gone));
            Assert.Equal(waiter, await db.Bookings.Where(b => b.Code == "MOVEDBKG").Select(b => b.UserId).SingleAsync());

            // Undone, the accounts are numbered in the order they were made, and the deleted one comes after them.
            await migrator.MigrateAsync("BigGroups");
            Assert.Equal(emails, await db.Database.SqlQueryRaw<string>("SELECT TOP 10 Email AS Value FROM AspNetUsers ORDER BY Id").ToListAsync());
            Assert.Equal([2, 5, 5], await db.Database.SqlQueryRaw<int>("SELECT TOP 10 UserId AS Value FROM Activities WHERE Subject = 'moved' ORDER BY Id").ToListAsync());
            Assert.Equal(2, await db.Database.SqlQueryRaw<int>("SELECT UserId AS Value FROM Bookings WHERE Code = 'MOVEDBKG'").SingleAsync());

            // A new account doesn't get the deleted one's number.
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO AspNetUsers (FullName, EmailConfirmed, PhoneNumberConfirmed, TwoFactorEnabled, LockoutEnabled, AccessFailedCount)
                VALUES (N'Next', 0, 0, 0, 0, 0);
                """);
            Assert.Equal(6, await db.Database.SqlQueryRaw<int>("SELECT Id AS Value FROM AspNetUsers WHERE FullName = N'Next'").SingleAsync());
            await db.Database.ExecuteSqlRawAsync("DELETE FROM AspNetUsers WHERE FullName = N'Next'");
            await migrator.MigrateAsync();
            return 0;
        });

        // A booking from before the emails is in English and owes nobody an email, and the emails can be taken away again.
        await site.Db(async db =>
        {
            var old = await db.Bookings.AsNoTracking().Include(b => b.Emails).SingleAsync(b => b.Code == "MOVEDBKG");
            Assert.Equal((Language.English, 0), (old.Language, old.Emails.Count));

            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync("AccountGuids");
            Assert.DoesNotContain("BookingEmails", await TablesIn(db));
            Assert.DoesNotContain("Language", await ColumnsOf(db, "Bookings"));
            await migrator.MigrateAsync();
            return 0;
        });

        var tables = await site.Db(TablesIn);
        Assert.DoesNotContain("Users", tables);
        Assert.DoesNotContain("Products", tables);
    }

    private static Task<List<string>> TablesIn(AppDbContext db) =>
        db.Database.SqlQueryRaw<string>("SELECT name AS Value FROM sys.tables").ToListAsync();

    private static Task<List<string>> ColumnsOf(AppDbContext db, string table) =>
        db.Database.SqlQuery<string>($"SELECT name AS Value FROM sys.columns WHERE object_id = OBJECT_ID({table})").ToListAsync();
}
