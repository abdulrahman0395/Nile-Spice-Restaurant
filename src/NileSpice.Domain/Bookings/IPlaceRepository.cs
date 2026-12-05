namespace NileSpice.Domain.Bookings;

public interface IPlaceRepository
{
    /// <summary>The tables and rooms on the floor now, without the removed ones. Tables first, by number.</summary>
    Task<List<Place>> ListAsync(CancellationToken cancellationToken);

    void Add(Place place);
}
