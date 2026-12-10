namespace NileSpice.Domain.Bookings;

public interface IBookingRepository
{
    /// <summary>
    /// Lets one change to the bookings or the floor happen at a time, until the lock is committed or let go, so two customers
    /// can't take the same table. Whatever was saved while holding it is kept only if it is committed.
    /// </summary>
    Task<IBookingLock> LockAsync(CancellationToken cancellationToken);

    /// <summary>
    /// The bookings holding their places for any of that time, with their places: not cancelled, and not ones nobody came to
    /// by <paramref name="now"/>.
    /// </summary>
    Task<List<Booking>> ListActiveAsync(DateTimeOffset from, DateTimeOffset to, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>The customer's bookings that still hold their places and haven't ended.</summary>
    Task<List<Booking>> ListUpcomingAsync(Guid customerId, DateTimeOffset now, CancellationToken cancellationToken);

    Task<Booking?> FindAsync(string code, CancellationToken cancellationToken);

    Task<bool> CodeTakenAsync(string code, CancellationToken cancellationToken);

    /// <summary>Whether a booking still holding its places has the place after <paramref name="now"/>.</summary>
    Task<bool> PlaceIsBookedAsync(int placeId, DateTimeOffset now, CancellationToken cancellationToken);

    void Add(Booking booking);

    /// <summary>Emails due by <paramref name="now"/> and not done yet, with their bookings, oldest first.</summary>
    Task<List<BookingEmail>> ListDueEmailsAsync(DateTimeOffset now, int take, CancellationToken cancellationToken);

    /// <summary>Reads the booking again, for changes saved elsewhere since it was loaded. False when it is gone.</summary>
    Task<bool> RefreshAsync(Booking booking, CancellationToken cancellationToken);

    /// <summary>Deletes the emails of bookings that ended before <paramref name="endedBefore"/>. Returns how many went.</summary>
    Task<int> ForgetEmailsAsync(DateTimeOffset endedBefore, CancellationToken cancellationToken);
}

public interface IBookingLock : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken);
}
