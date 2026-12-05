using NileSpice.Application.Abstractions;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Application.Messaging;
using NileSpice.Domain.Activities;
using NileSpice.Domain.Bookings;
using NileSpice.Domain.Common;
using NileSpice.Domain.Users;

namespace NileSpice.Application.Bookings;

public sealed record PlaceDto(int Id, PlaceKind Kind, int Number, int Seats, int X, int Y)
{
    public PlaceShape Shape => PlaceShape.Of(Kind, Seats);

    /// <summary>How the history names it.</summary>
    public string EnglishName => Kind == PlaceKind.Room ? $"Family room {Number}" : $"Table {Number}";

    internal static PlaceDto From(Place place) => new(place.Id, place.Kind, place.Number, place.Seats, place.X, place.Y);
}

/// <param name="Crowded">True when the floor had no empty spot, so it stands on others until the admin moves it.</param>
public sealed record AddedPlace(PlaceDto Place, bool Crowded);

[RequireSignIn(Roles.Admin)]
public sealed record ListPlacesQuery : IQuery<IReadOnlyList<PlaceDto>>;

/// <summary>Adds a table or room with the next free number, in the first empty spot on the floor.</summary>
[RequireSignIn(Roles.Admin)]
public sealed record AddPlaceCommand(PlaceKind Kind, int Seats) : ICommand<AddedPlace>, ITracked
{
    public TrackedAction Describe(Result result) =>
        new(ActivityKind.AddPlace, Subject: result is Result<AddedPlace> { IsSuccess: true } added ? added.Value.Place.EnglishName : null);
}

[RequireSignIn(Roles.Admin)]
public sealed record EditPlaceCommand(int Id, int Number, int Seats) : ICommand<PlaceDto>, ITracked
{
    public TrackedAction Describe(Result result) =>
        new(ActivityKind.EditPlace, Subject: result is Result<PlaceDto> { IsSuccess: true } edited ? edited.Value.EnglishName : null);
}

/// <summary>Moves a place on the floor. It stops at the walls, so it may end up short of (X, Y).</summary>
[RequireSignIn(Roles.Admin)]
public sealed record MovePlaceCommand(int Id, int X, int Y) : ICommand<PlaceDto>, ITracked
{
    public TrackedAction Describe(Result result) =>
        new(ActivityKind.EditPlace, Subject: result is Result<PlaceDto> { IsSuccess: true } moved ? moved.Value.EnglishName : null);
}

[RequireSignIn(Roles.Admin)]
public sealed record RemovePlaceCommand(int Id) : ICommand<PlaceDto>, ITracked
{
    public TrackedAction Describe(Result result) =>
        new(ActivityKind.DeletePlace, Subject: result is Result<PlaceDto> { IsSuccess: true } removed ? removed.Value.EnglishName : null);
}

internal sealed class ListPlacesHandler(IPlaceRepository places) : IRequestHandler<ListPlacesQuery, Result<IReadOnlyList<PlaceDto>>>
{
    public async Task<Result<IReadOnlyList<PlaceDto>>> Handle(ListPlacesQuery request, CancellationToken cancellationToken) =>
        Result<IReadOnlyList<PlaceDto>>.Success([.. (await places.ListAsync(cancellationToken)).Select(PlaceDto.From)]);
}

internal sealed class AddPlaceHandler(IPlaceRepository places, IUnitOfWork unitOfWork) : IRequestHandler<AddPlaceCommand, Result<AddedPlace>>
{
    public async Task<Result<AddedPlace>> Handle(AddPlaceCommand request, CancellationToken cancellationToken)
    {
        var all = await places.ListAsync(cancellationToken);
        var number = all.Where(p => p.Kind == request.Kind).Select(p => p.Number).DefaultIfEmpty().Max() + 1;
        var (min, max) = Place.SeatsFor(request.Kind);
        var spot = FloorPlan.SpotFor(PlaceShape.Of(request.Kind, Math.Clamp(request.Seats, min, max)), all.Select(p => (p.Shape, p.X, p.Y)));

        var created = Place.Create(request.Kind, Math.Min(number, Place.MaxNumber), request.Seats, spot.X, spot.Y);
        if (created.IsFailure) return Result<AddedPlace>.Failure(created.Errors);
        if (Place.NumberTaken(all, request.Kind, created.Value.Number)) return NumberTaken(request.Kind);

        places.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new AddedPlace(PlaceDto.From(created.Value), !spot.Empty);
    }

    internal static Error NumberTaken(PlaceKind kind) => kind == PlaceKind.Room ? PlaceErrors.RoomNumberTaken : PlaceErrors.TableNumberTaken;
}

internal sealed class EditPlaceHandler(IPlaceRepository places, IUnitOfWork unitOfWork) : IRequestHandler<EditPlaceCommand, Result<PlaceDto>>
{
    public async Task<Result<PlaceDto>> Handle(EditPlaceCommand request, CancellationToken cancellationToken)
    {
        var all = await places.ListAsync(cancellationToken);
        var place = all.Find(p => p.Id == request.Id);
        if (place is null) return PlaceErrors.NotFound;

        var changed = place.Change(request.Number, request.Seats);
        if (changed.IsFailure) return Result<PlaceDto>.Failure(changed.Errors);
        if (Place.NumberTaken(all, place.Kind, request.Number, except: place)) return AddPlaceHandler.NumberTaken(place.Kind);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return PlaceDto.From(place);
    }
}

internal sealed class MovePlaceHandler(IPlaceRepository places, IUnitOfWork unitOfWork) : IRequestHandler<MovePlaceCommand, Result<PlaceDto>>
{
    public async Task<Result<PlaceDto>> Handle(MovePlaceCommand request, CancellationToken cancellationToken)
    {
        var place = (await places.ListAsync(cancellationToken)).Find(p => p.Id == request.Id);
        if (place is null) return PlaceErrors.NotFound;

        place.MoveTo(request.X, request.Y);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return PlaceDto.From(place);
    }
}

internal sealed class RemovePlaceHandler(IPlaceRepository places, IUnitOfWork unitOfWork, TimeProvider clock)
    : IRequestHandler<RemovePlaceCommand, Result<PlaceDto>>
{
    public async Task<Result<PlaceDto>> Handle(RemovePlaceCommand request, CancellationToken cancellationToken)
    {
        var place = (await places.ListAsync(cancellationToken)).Find(p => p.Id == request.Id);
        if (place is null) return PlaceErrors.NotFound;

        place.Remove(clock.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return PlaceDto.From(place);
    }
}
