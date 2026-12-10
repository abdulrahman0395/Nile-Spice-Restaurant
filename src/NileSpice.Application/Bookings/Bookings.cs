using NileSpice.Application.Abstractions;
using NileSpice.Application.Abstractions.Identity;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Application.Messaging;
using NileSpice.Domain.Activities;
using NileSpice.Domain.Bookings;
using NileSpice.Domain.Common;
using NileSpice.Domain.Restaurant;
using NileSpice.Domain.Users;

namespace NileSpice.Application.Bookings;

public sealed record BookingDto(
    string Code, DateTimeOffset StartsAt, DateTimeOffset EndsAt, int Guests, string? Note, IReadOnlyList<PlaceDto> Places,
    DateTimeOffset CreatedAt, DateTimeOffset? CancelledAt, DateTimeOffset? ArrivedAt, Guid CustomerId, string CustomerName, string? CustomerPhone)
{
    /// <summary>True as well when nobody came, so it cancelled itself. <see cref="CancelledAt"/> is then when that happened.</summary>
    public bool IsCancelled => CancelledAt is not null;

    /// <summary>Nobody came by <see cref="NoShowAt"/>, so the booking cancelled itself.</summary>
    public bool NobodyCame { get; init; }

    public bool HasArrived => ArrivedAt is not null;

    public int Minutes => (int)(EndsAt - StartsAt).TotalMinutes;

    /// <summary>The same as <see cref="Booking.NoShowAt"/>.</summary>
    public DateTimeOffset NoShowAt => StartsAt.AddMinutes(Booking.NoShowAfter);

    /// <summary>Still waiting for the guests, who can come until <see cref="NoShowAt"/>.</summary>
    public bool IsWaiting(DateTimeOffset now) => !IsCancelled && !HasArrived && now < NoShowAt;

    /// <summary>
    /// The same rule as <see cref="Booking.Cancel"/>: customers until it starts, the staff until it cancels itself, nobody once
    /// the guests are in.
    /// </summary>
    public bool CanCancel(DateTimeOffset now, bool byStaff) => IsWaiting(now) && (byStaff || now < StartsAt);

    /// <summary>The same rule as <see cref="Booking.MarkArrived"/>.</summary>
    public bool CanMarkArrived(DateTimeOffset now) => IsWaiting(now) && now >= StartsAt.AddMinutes(-Booking.EarlyArrival);

    /// <summary>How the history names it.</summary>
    public string EnglishName => $"{string.Join(" + ", Places.Select(p => p.EnglishName))} ({Code})";
}

/// <summary>
/// Reads bookings with the names of their places and customers. One nobody came to reads as cancelled. Changes go through the
/// repository instead.
/// </summary>
public interface IBookingReader
{
    Task<BookingDto?> FindAsync(string code, CancellationToken cancellationToken);

    /// <summary>The latest first.</summary>
    Task<IReadOnlyList<BookingDto>> ListForCustomerAsync(Guid customerId, CancellationToken cancellationToken);

    /// <summary>The ones starting in that stretch of time, cancelled ones too, the earliest first.</summary>
    Task<IReadOnlyList<BookingDto>> ListStartingAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken);
}

/// <param name="Full">True when nothing free seats the group then.</param>
public sealed record StartTime(int Minutes, bool Full);

/// <param name="FreeAt">For a taken place: the next start time that day when the group could have it.</param>
public sealed record PlaceOption(PlaceDto Place, PlaceState State, int? FreeAt);

/// <summary>What a group can book on one day, for one length of time, at one start time.</summary>
/// <param name="Day">Null when no day has a time left to book.</param>
/// <param name="MaxGuests">The biggest group the site books.</param>
/// <param name="CanStayLonger">True when the stay can be half an hour longer and still end by closing time.</param>
/// <param name="Time">Null when the day has no time left for that length.</param>
/// <param name="Pick">The places chosen so far that are still open to the group.</param>
/// <param name="Ready">True when the pick can be booked as it is.</param>
public sealed record BookingFloor(
    IReadOnlyList<DateOnly> Days, DateOnly? Day, int Guests, int MaxGuests, int Length, bool CanStayLonger, IReadOnlyList<StartTime> Times, int? Time,
    IReadOnlyList<PlaceOption> Places, bool Combining, bool CanBook, IReadOnlyList<int> Pick, bool Ready)
{
    public int PickedSeats => Places.Where(p => Pick.Contains(p.Place.Id)).Sum(p => p.Place.Seats);
}

/// <summary>Anyone can look. Whatever is missing or no longer possible falls back to the first time with room for the group.</summary>
public sealed record GetBookingFloorQuery(DateOnly? Day, int? Time, int? Length, int? Guests, IReadOnlyList<int> Pick) : IQuery<BookingFloor>
{
    public const int DefaultGuests = 2;
}

[RequireSignIn(Roles.Customer)]
/// <param name="Language">The language of the page it was booked on. The guest's emails come in it.</param>
public sealed record BookTableCommand(DateOnly Day, int Time, int Length, int Guests, IReadOnlyList<int> Pick, string? Note, Language Language = Language.English)
    : ICommand<BookingDto>, ITracked
{
    public TrackedAction Describe(Result result) =>
        new(ActivityKind.BookTable, Subject: result is Result<BookingDto> { IsSuccess: true } booked ? booked.Value.EnglishName : null);
}

/// <summary>Customers cancel their own bookings. Admins can cancel anyone's.</summary>
[RequireSignIn]
/// <param name="By">Who wanted it cancelled. Staff say so for someone else's booking; on your own, you are the guest.</param>
public sealed record CancelBookingCommand(string Code, CancelledBy? By = null) : ICommand<BookingDto>, ITracked
{
    public TrackedAction Describe(Result result) =>
        new(ActivityKind.CancelBooking, Subject: result is Result<BookingDto> { IsSuccess: true } cancelled ? cancelled.Value.EnglishName : null);
}

/// <summary>The staff at the door let the guests in, usually after scanning the code on their ticket.</summary>
[RequireSignIn(Permission.MarkArrived)]
public sealed record MarkArrivedCommand(string Code) : ICommand<BookingDto>, ITracked
{
    public TrackedAction Describe(Result result) =>
        new(ActivityKind.MarkArrived, Subject: result is Result<BookingDto> { IsSuccess: true } arrived ? arrived.Value.EnglishName : null);
}

[RequireSignIn(Roles.Customer)]
public sealed record ListMyBookingsQuery : IQuery<IReadOnlyList<BookingDto>>;

/// <summary>Only the customer who booked it and the staff can see a booking. To anyone else it doesn't exist.</summary>
[RequireSignIn]
public sealed record GetBookingQuery(string Code) : IQuery<BookingDto>;

/// <param name="Today">The day of bookings going on now.</param>
public sealed record DayBookings(DateOnly Day, DateOnly Today, IReadOnlyList<BookingDto> Bookings);

/// <summary>Without a day, the one going on now. A day runs into the next morning, so late bookings stay with their evening.</summary>
[RequireSignIn(Permission.SeeBookings)]
public sealed record ListDayBookingsQuery(DateOnly? Day) : IQuery<DayBookings>;

internal static class FloorLoading
{
    public static async Task<Floor> FloorAsync(
        this IBookingRepository bookings, IEnumerable<Place> places, DateTimeOffset from, DateTimeOffset to, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var active = await bookings.ListActiveAsync(from, to, now, cancellationToken);
        return new Floor(
            [.. places.Select(p => p.Bookable())],
            [.. active.SelectMany(b => b.Places.Select(p => new BusyPlace(p.PlaceId, b.StartsAt, b.EndsAt)))]);
    }

    public static BookablePlace Bookable(this Place place) => new(place.Id, place.Kind, place.Seats);
}

internal sealed class GetBookingFloorHandler(IPlaceRepository places, IBookingRepository bookings, ISiteContent site, TimeProvider clock)
    : IRequestHandler<GetBookingFloorQuery, Result<BookingFloor>>
{
    public async Task<Result<BookingFloor>> Handle(GetBookingFloorQuery request, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var week = site.Current.Hours;
        var floorPlaces = await places.ListAsync(cancellationToken);
        var all = floorPlaces.Select(PlaceDto.From).ToList();
        var maxGuests = Floor.MaxGuests([.. floorPlaces.Select(p => p.Bookable())]);
        var guests = Math.Clamp(request.Guests ?? GetBookingFloorQuery.DefaultGuests, Booking.MinGuests, maxGuests);
        var length = request.Length is { } asked && BookingTimes.IsLength(asked) ? asked : BookingTimes.DefaultLength;
        var days = BookingTimes.Days(week, now);

        DateOnly? chosenDay = request.Day is { } asking && days.Contains(asking) ? asking : days.Count > 0 ? days[0] : null;
        var starts = chosenDay is { } d ? BookingTimes.StartsAfter(week, d, length, now) : [];
        if (chosenDay is not { } day || starts.Count == 0)
        {
            return new BookingFloor(
                days, chosenDay, guests, maxGuests, length, CanStayLonger: false, [], null,
                [.. all.Select(p => new PlaceOption(p, PlaceState.Taken, null))], false, false, [], false);
        }

        var floor = await bookings.FloorAsync(floorPlaces, CairoTime.At(day, starts[0]), CairoTime.At(day, starts[^1] + length), now, cancellationToken);
        var choices = starts.ToDictionary(start => start, start => floor.For(guests, CairoTime.At(day, start), CairoTime.At(day, start + length)));
        var times = starts.Select(start => new StartTime(start, !choices[start].CanBook)).ToList();
        var time = request.Time is { } t && choices.ContainsKey(t) ? t : (times.FirstOrDefault(s => !s.Full) ?? times[0]).Minutes;
        var choice = choices[time];
        var canStayLonger = BookingTimes.StartsAfter(week, day, length + BookingTimes.Step, now).Contains(time);

        int? FreeAt(int placeId) =>
            starts.Where(start => start > time && choices[start].States[placeId] == PlaceState.Open).Select(start => (int?)start).FirstOrDefault();

        var options = all.Select(p => new PlaceOption(p, choice.States[p.Id], choice.States[p.Id] == PlaceState.Taken ? FreeAt(p.Id) : null)).ToList();
        var pick = request.Pick.Distinct().Where(id => choice.States.GetValueOrDefault(id, PlaceState.Taken) == PlaceState.Open).ToList();
        if (pick.Count > 0)
        {
            // Tables and family rooms aren't taken together, so picking one kind lets go of the other.
            var kinds = all.ToDictionary(p => p.Id, p => p.Kind);
            var latest = kinds[pick[^1]];
            pick = [.. pick.Where(id => kinds[id] == latest)];
        }
        if (!choice.Combining) pick = [.. pick.Take(1)];

        return new BookingFloor(
            days, day, guests, maxGuests, length, canStayLonger, times, time, options, choice.Combining, choice.CanBook, pick,
            floor.Check(choice, pick).IsSuccess);
    }
}

internal sealed class BookTableHandler(
    IPlaceRepository places, IBookingRepository bookings, IBookingReader reader, IUnitOfWork unitOfWork, ISiteContent site, ICurrentUser me,
    TimeProvider clock) : IRequestHandler<BookTableCommand, Result<BookingDto>>
{
    public async Task<Result<BookingDto>> Handle(BookTableCommand request, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var week = site.Current.Hours;
        List<Error> errors = [.. Booking.Check(request.Guests, request.Note).Errors];
        if (!BookingTimes.IsLength(request.Length)) errors.Add(BookingErrors.LengthOutOfRange);
        else if (!BookingTimes.Days(week, now).Contains(request.Day) || !BookingTimes.StartsAfter(week, request.Day, request.Length, now).Contains(request.Time))
            errors.Add(BookingErrors.TimeUnavailable);
        if (errors.Count > 0) return Result<BookingDto>.Failure(errors);

        var from = CairoTime.At(request.Day, request.Time);
        var to = CairoTime.At(request.Day, request.Time + request.Length);
        var customerId = me.Id!.Value;

        await using var held = await bookings.LockAsync(cancellationToken);
        var own = Booking.CheckCustomer(await bookings.ListUpcomingAsync(customerId, now, cancellationToken), from, to);
        if (own.IsFailure) return Result<BookingDto>.Failure(own.Errors);

        var floor = await bookings.FloorAsync(await places.ListAsync(cancellationToken), from, to, now, cancellationToken);
        var free = floor.Check(floor.For(request.Guests, from, to), request.Pick);
        if (free.IsFailure) return Result<BookingDto>.Failure(free.Errors);

        var code = Booking.NewCode();
        while (await bookings.CodeTakenAsync(code, cancellationToken)) code = Booking.NewCode();

        bookings.Add(Booking.Create(code, customerId, from, to, request.Guests, request.Note, request.Pick, now, request.Language).Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await held.CommitAsync(cancellationToken);
        return (await reader.FindAsync(code, cancellationToken))!;
    }
}

internal sealed class CancelBookingHandler(IBookingRepository bookings, IBookingReader reader, IUnitOfWork unitOfWork, ICurrentUser me, TimeProvider clock)
    : IRequestHandler<CancelBookingCommand, Result<BookingDto>>
{
    public async Task<Result<BookingDto>> Handle(CancelBookingCommand request, CancellationToken cancellationToken)
    {
        var booking = await bookings.FindAsync(request.Code, cancellationToken);
        var byStaff = me.Can(Permission.CancelBookings);
        if (booking is null || (booking.UserId != me.Id && !byStaff)) return BookingErrors.NotFound;

        var now = clock.GetUtcNow();
        var allowed = booking.CanCancel(now, byStaff);
        if (allowed.IsFailure) return Result<BookingDto>.Failure(allowed.Errors);
        if ((booking.UserId == me.Id ? CancelledBy.Guest : request.By) is not { } by) return BookingErrors.WhoCancels;

        var cancelled = booking.Cancel(now, byStaff, by);
        if (cancelled.IsFailure) return Result<BookingDto>.Failure(cancelled.Errors);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (await reader.FindAsync(booking.Code, cancellationToken))!;
    }
}

internal sealed class MarkArrivedHandler(IBookingRepository bookings, IBookingReader reader, IUnitOfWork unitOfWork, TimeProvider clock)
    : IRequestHandler<MarkArrivedCommand, Result<BookingDto>>
{
    public async Task<Result<BookingDto>> Handle(MarkArrivedCommand request, CancellationToken cancellationToken)
    {
        var booking = await bookings.FindAsync(request.Code, cancellationToken);
        if (booking is null) return BookingErrors.NotFound;

        var arrived = booking.MarkArrived(clock.GetUtcNow());
        if (arrived.IsFailure) return Result<BookingDto>.Failure(arrived.Errors);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (await reader.FindAsync(booking.Code, cancellationToken))!;
    }
}

internal static class BookingPrivacy
{
    /// <summary>Only staff who call guests, and the guest, see the mobile number.</summary>
    public static BookingDto SeenBy(this BookingDto booking, ICurrentUser me) =>
        booking.CustomerId == me.Id || me.Can(Permission.SeeGuestPhones) ? booking : booking with { CustomerPhone = null };
}

internal sealed class ListMyBookingsHandler(IBookingReader reader, ICurrentUser me) : IRequestHandler<ListMyBookingsQuery, Result<IReadOnlyList<BookingDto>>>
{
    public async Task<Result<IReadOnlyList<BookingDto>>> Handle(ListMyBookingsQuery request, CancellationToken cancellationToken) =>
        Result<IReadOnlyList<BookingDto>>.Success(await reader.ListForCustomerAsync(me.Id!.Value, cancellationToken));
}

internal sealed class GetBookingHandler(IBookingReader reader, ICurrentUser me) : IRequestHandler<GetBookingQuery, Result<BookingDto>>
{
    public async Task<Result<BookingDto>> Handle(GetBookingQuery request, CancellationToken cancellationToken)
    {
        var booking = await reader.FindAsync(request.Code, cancellationToken);
        var canSee = booking is not null && (booking.CustomerId == me.Id || me.Can(Permission.SeeBookings));
        return canSee ? booking!.SeenBy(me) : BookingErrors.NotFound;
    }
}

internal sealed class ListDayBookingsHandler(IBookingReader reader, ISiteContent site, TimeProvider clock, ICurrentUser me)
    : IRequestHandler<ListDayBookingsQuery, Result<DayBookings>>
{
    public async Task<Result<DayBookings>> Handle(ListDayBookingsQuery request, CancellationToken cancellationToken)
    {
        var week = site.Current.Hours;
        var today = BookingTimes.DayOf(week, clock.GetUtcNow());
        var day = request.Day ?? today;
        var (from, to) = BookingTimes.Window(week, day);
        var bookings = await reader.ListStartingAsync(from, to, cancellationToken);
        return new DayBookings(day, today, [.. bookings.Select(booking => booking.SeenBy(me))]);
    }
}
