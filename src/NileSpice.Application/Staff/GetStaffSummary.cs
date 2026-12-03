using NileSpice.Application.Abstractions.Identity;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Application.Menu;
using NileSpice.Application.Messaging;
using NileSpice.Domain.Common;
using NileSpice.Domain.Dishes;
using NileSpice.Domain.Users;

namespace NileSpice.Application.Staff;

public sealed record StaffSummary(string Name, int DishCount, int TeamCount, IReadOnlyList<MenuItem> TopDishes);

[RequireSignIn(Roles.Admin, Roles.Employee)]
public sealed record GetStaffSummaryQuery(int TopDishes) : IQuery<StaffSummary>;

internal sealed class GetStaffSummaryHandler(IDishRepository dishes, IMenuReader menu, IUserAccounts users, ICurrentUser currentUser)
    : IRequestHandler<GetStaffSummaryQuery, Result<StaffSummary>>
{
    public async Task<Result<StaffSummary>> Handle(GetStaffSummaryQuery request, CancellationToken cancellationToken)
    {
        var me = await users.FindAsync(currentUser.Id!.Value, cancellationToken);
        return new StaffSummary(
            me?.FullName ?? "",
            await dishes.CountAsync(cancellationToken),
            await users.CountInRoleAsync(Roles.Employee, cancellationToken),
            await menu.ListTopAsync(request.TopDishes, cancellationToken));
    }
}
