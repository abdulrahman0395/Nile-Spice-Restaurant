using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NileSpice.Domain.Bookings;

namespace NileSpice.Infrastructure.Persistence;

internal sealed class BookingRepository(AppDbContext db) : IBookingRepository
{
    public async Task<IBookingLock> LockAsync(CancellationToken cancellationToken)
    {
        var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // Waits for whoever holds it. The lock belongs to the transaction, so it is let go however the request ends.
        await db.Database.ExecuteSqlRawAsync(
            """
            DECLARE @result int;
            EXEC @result = sp_getapplock @Resource = 'bookings', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 15000;
            IF @result < 0 THROW 50000, 'The bookings stayed busy for too long.', 1;
            """,
            cancellationToken);
        return new BookingLock(transaction);
    }

    public Task<List<Booking>> ListActiveAsync(DateTimeOffset from, DateTimeOffset to, DateTimeOffset now, CancellationToken cancellationToken) =>
        Holding(now).Include(b => b.Places).Where(b => b.StartsAt < to && from < b.EndsAt).ToListAsync(cancellationToken);

    public Task<List<Booking>> ListUpcomingAsync(Guid customerId, DateTimeOffset now, CancellationToken cancellationToken) =>
        Holding(now).Where(b => b.UserId == customerId && b.EndsAt > now).ToListAsync(cancellationToken);

    public Task<Booking?> FindAsync(string code, CancellationToken cancellationToken) =>
        db.Bookings.Include(b => b.Places).FirstOrDefaultAsync(b => b.Code == code, cancellationToken);

    public Task<bool> CodeTakenAsync(string code, CancellationToken cancellationToken) => db.Bookings.AnyAsync(b => b.Code == code, cancellationToken);

    public Task<bool> PlaceIsBookedAsync(int placeId, DateTimeOffset now, CancellationToken cancellationToken) =>
        Holding(now).AnyAsync(b => b.EndsAt > now && b.Places.Any(p => p.PlaceId == placeId), cancellationToken);

    public void Add(Booking booking) => db.Bookings.Add(booking);

    // Not cancelled, and somebody came or still can. The same rule as Booking.NobodyCame, in a form the database runs.
    private IQueryable<Booking> Holding(DateTimeOffset now)
    {
        var startedBefore = now.AddMinutes(-Booking.NoShowAfter);
        return db.Bookings.Where(b => b.CancelledAt == null && (b.ArrivedAt != null || b.StartsAt > startedBefore));
    }

    private sealed class BookingLock(IDbContextTransaction transaction) : IBookingLock
    {
        public Task CommitAsync(CancellationToken cancellationToken) => transaction.CommitAsync(cancellationToken);

        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }
}
