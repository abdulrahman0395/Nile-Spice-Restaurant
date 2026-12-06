using Microsoft.EntityFrameworkCore;
using NileSpice.Application.Bookings;
using NileSpice.Domain.Bookings;

namespace NileSpice.Infrastructure.Persistence;

internal sealed class BookingReader(AppDbContext db, TimeProvider clock) : IBookingReader
{
    public async Task<BookingDto?> FindAsync(string code, CancellationToken cancellationToken) =>
        (await ReadAsync(db.Bookings.Where(b => b.Code == code), cancellationToken)).FirstOrDefault();

    public async Task<IReadOnlyList<BookingDto>> ListForCustomerAsync(Guid customerId, CancellationToken cancellationToken) =>
        [.. (await ReadAsync(db.Bookings.Where(b => b.UserId == customerId), cancellationToken)).OrderByDescending(b => b.StartsAt)];

    public async Task<IReadOnlyList<BookingDto>> ListStartingAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken) =>
        [.. (await ReadAsync(db.Bookings.Where(b => b.StartsAt >= from && b.StartsAt < to), cancellationToken)).OrderBy(b => b.StartsAt).ThenBy(b => b.CreatedAt)];

    private async Task<List<BookingDto>> ReadAsync(IQueryable<Booking> bookings, CancellationToken cancellationToken)
    {
        var rows = await (
            from b in bookings
            join u in db.Users on b.UserId equals u.Id
            select new
            {
                b.Code, b.StartsAt, b.EndsAt, b.Guests, b.Note, b.CreatedAt, b.CancelledAt, b.ArrivedAt, b.UserId, u.FullName, u.PhoneNumber,
                PlaceIds = b.Places.Select(p => p.PlaceId).ToList()
            }).AsNoTracking().ToListAsync(cancellationToken);

        // Removed places are still read, so old bookings keep their names.
        var ids = rows.SelectMany(r => r.PlaceIds).Distinct().ToList();
        var places = await db.Places.AsNoTracking().Where(p => ids.Contains(p.Id))
            .Select(p => new PlaceDto(p.Id, p.Kind, p.Number, p.Seats, p.X, p.Y)).ToDictionaryAsync(p => p.Id, cancellationToken);

        var now = clock.GetUtcNow();
        return
        [
            .. rows.Select(r => Settled(new BookingDto(
                r.Code, r.StartsAt, r.EndsAt, r.Guests, r.Note,
                [.. r.PlaceIds.Select(id => places[id]).OrderBy(p => p.Kind).ThenBy(p => p.Number)],
                r.CreatedAt, r.CancelledAt, r.ArrivedAt, r.UserId, r.FullName ?? "", r.PhoneNumber), now))
        ];
    }

    // Nothing is saved when nobody comes, so a booking nobody came to is read as cancelled from then on.
    private static BookingDto Settled(BookingDto booking, DateTimeOffset now) =>
        booking.IsCancelled || booking.HasArrived || now < booking.NoShowAt ? booking : booking with { CancelledAt = booking.NoShowAt, NobodyCame = true };
}
