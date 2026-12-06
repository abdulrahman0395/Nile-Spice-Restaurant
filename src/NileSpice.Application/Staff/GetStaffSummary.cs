using NileSpice.Application.Abstractions;
using NileSpice.Application.Abstractions.Identity;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Application.Bookings;
using NileSpice.Application.Menu;
using NileSpice.Application.Messaging;
using NileSpice.Domain.Bookings;
using NileSpice.Domain.Common;
using NileSpice.Domain.Dishes;
using NileSpice.Domain.Users;

namespace NileSpice.Application.Staff;

/// <param name="BookingsToday">Not counting cancelled ones, for the day of bookings going on now.</param>
public sealed record StaffSummary(string Name, int DishCount, int TeamCount, IReadOnlyList<MenuItem> TopDishes, int BookingsToday, int GuestsToday);

[RequireSignIn(Permission.SeeStaffPages)]
public sealed record GetStaffSummaryQuery(int TopDishes) : IQuery<StaffSummary>;

internal sealed class GetStaffSummaryHandler(
    IDishRepository dishes, IMenuReader menu, IUserAccounts users, IBookingReader bookings, ISiteContent site, ICurrentUser currentUser, TimeProvider clock)
    : IRequestHandler<GetStaffSummaryQuery, Result<StaffSummary>>
{
    public async Task<Result<StaffSummary>> Handle(GetStaffSummaryQuery request, CancellationToken cancellationToken)
    {
        var me = await users.FindAsync(currentUser.Id!.Value, cancellationToken);
        var week = site.Current.Hours;
        var (from, to) = BookingTimes.Window(week, BookingTimes.DayOf(week, clock.GetUtcNow()));
        var today = (await bookings.ListStartingAsync(from, to, cancellationToken)).Where(b => !b.IsCancelled).ToList();
        return new StaffSummary(
            me?.FullName ?? "",
            await dishes.CountAsync(cancellationToken),
            await CountStaffAsync(cancellationToken),
            await menu.ListTopAsync(request.TopDishes, cancellationToken),
            today.Count,
            today.Sum(b => b.Guests));
    }

    private async Task<int> CountStaffAsync(CancellationToken cancellationToken)
    {
        var count = 0;
        foreach (var role in Roles.Staff) count += await users.CountInRoleAsync(role, cancellationToken);
        return count;
    }
}
