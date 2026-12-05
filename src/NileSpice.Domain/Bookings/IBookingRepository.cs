namespace NileSpice.Domain.Bookings;

public interface IBookingRepository
{
    /// <summary>
    /// Lets one change to the bookings or the floor happen at a time, until the lock is committed or let go, so two customers
    /// can't take the same table. Whatever was saved while holding it is kept only if it is committed.
    /// </summary>
    Task<IBookingLock> LockAsync(CancellationToken cancellationToken);

    /// <summary>The bookings, not cancelled, for any of that time, with their places.</summary>
    Task<List<Booking>> ListActiveAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken);

    /// <summary>The customer's bookings that aren't cancelled and haven't ended.</summary>
    Task<List<Booking>> ListUpcomingAsync(int customerId, DateTimeOffset now, CancellationToken cancellationToken);

    Task<Booking?> FindAsync(string code, CancellationToken cancellationToken);

    Task<bool> CodeTakenAsync(string code, CancellationToken cancellationToken);

    /// <summary>Whether a booking that isn't cancelled holds the place after <paramref name="now"/>.</summary>
    Task<bool> PlaceIsBookedAsync(int placeId, DateTimeOffset now, CancellationToken cancellationToken);

    void Add(Booking booking);
}

public interface IBookingLock : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken);
}
