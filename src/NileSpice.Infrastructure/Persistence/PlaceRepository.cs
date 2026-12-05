using Microsoft.EntityFrameworkCore;
using NileSpice.Domain.Bookings;

namespace NileSpice.Infrastructure.Persistence;

internal sealed class PlaceRepository(AppDbContext db) : IPlaceRepository
{
    public Task<List<Place>> ListAsync(CancellationToken cancellationToken) =>
        db.Places.Where(p => p.RemovedAt == null).OrderBy(p => p.Kind == PlaceKind.Room).ThenBy(p => p.Number).ToListAsync(cancellationToken);

    public void Add(Place place) => db.Places.Add(place);
}
