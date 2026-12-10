using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NileSpice.Domain.Bookings;
using NileSpice.Domain.Common;

namespace NileSpice.IntegrationTests;

/// <summary>The emails a booking owes are kept with it. These bookings are years old, so no other test's emails are due before them.</summary>
[Collection("site")]
public class BookingEmailStoreTests(Site site) : IAsyncLifetime
{
    private static readonly DateTimeOffset Long = new(2020, 3, 1, 12, 0, 0, TimeSpan.Zero);
    private readonly List<string> _codes = [];

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => site.Db(db => db.Bookings.Where(b => _codes.Contains(b.Code)).ExecuteDeleteAsync());

    [Fact]
    public async Task Booking_stores_its_language_and_emails()
    {
        var code = await Insert(Long.AddDays(5), Long, Language.Arabic);

        var saved = await site.Db(db => db.Bookings.AsNoTracking().Include(b => b.Emails).SingleAsync(b => b.Code == code));

        Assert.Equal(Language.Arabic, saved.Language);
        Assert.Equal(
            [(BookingEmailKind.Confirmation, Long), (BookingEmailKind.Reminder, Long.AddDays(5).AddHours(-3)), (BookingEmailKind.NobodyCame, Long.AddDays(5).AddMinutes(30))],
            saved.Emails.OrderBy(e => e.DueAt).Select(e => (e.Kind, e.DueAt)));
    }

    [Fact]
    public async Task Due_emails_come_oldest_first_and_only_once_due()
    {
        var first = await Insert(Long.AddDays(5), Long);
        var second = await Insert(Long.AddDays(5), Long.AddMinutes(1));
        var third = await Insert(Long.AddDays(5), Long.AddMinutes(2));
        await site.Db(async db =>
        {
            var done = await db.Set<BookingEmail>().SingleAsync(e => e.Booking.Code == first && e.Kind == BookingEmailKind.Confirmation);
            done.Sent(Long);
            return await db.SaveChangesAsync();
        });

        var due = await Repository(r => r.ListDueEmailsAsync(Long.AddMinutes(1), 10, CancellationToken.None));
        Assert.Equal([(second, BookingEmailKind.Confirmation)], due.Select(e => (e.Booking.Code, e.Kind)));

        var later = await Repository(r => r.ListDueEmailsAsync(Long.AddMinutes(2), 10, CancellationToken.None));
        Assert.Equal([second, third], later.Select(e => e.Booking.Code));

        var limited = await Repository(r => r.ListDueEmailsAsync(Long.AddMinutes(2), 1, CancellationToken.None));
        Assert.Equal([second], limited.Select(e => e.Booking.Code));
    }

    [Fact]
    public async Task Emails_of_bookings_long_over_are_forgotten()
    {
        var over = await Insert(Long.AddDays(5), Long);
        var recent = await Insert(Long.AddDays(40), Long);

        await Repository(r => r.ForgetEmailsAsync(Long.AddDays(20), CancellationToken.None));

        var left = await site.Db(db => db.Set<BookingEmail>().Where(e => _codes.Contains(e.Booking.Code)).Select(e => e.Booking.Code).Distinct().ToListAsync());
        Assert.Equal([recent], left);
        Assert.True(await site.Db(db => db.Bookings.AnyAsync(b => b.Code == over)));
    }

    private async Task<string> Insert(DateTimeOffset startsAt, DateTimeOffset now, Language language = Language.English)
    {
        var code = Booking.NewCode();
        _codes.Add(code);
        await site.Db(async db =>
        {
            var userId = await db.Users.Where(u => u.Email == Site.Customer).Select(u => u.Id).SingleAsync();
            var place = await db.Places.Select(p => p.Id).FirstAsync();
            db.Bookings.Add(Booking.Create(code, userId, startsAt, startsAt.AddHours(2), 2, null, [place], now, language).Value);
            return await db.SaveChangesAsync();
        });
        return code;
    }

    private async Task<T> Repository<T>(Func<IBookingRepository, Task<T>> use)
    {
        await using var scope = site.Services.CreateAsyncScope();
        return await use(scope.ServiceProvider.GetRequiredService<IBookingRepository>());
    }
}
