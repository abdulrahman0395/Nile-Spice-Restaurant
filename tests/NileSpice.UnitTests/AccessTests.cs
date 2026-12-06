using NileSpice.Domain.Users;

namespace NileSpice.UnitTests;

public class AccessTests
{
    // Who may do each thing, as agreed with the restaurant.
    [Theory]
    [InlineData(Permission.SeeStaffPages, "Owner Manager Host Chef Waiter")]
    [InlineData(Permission.SeeBookings, "Owner Manager Host Waiter")]
    [InlineData(Permission.SeeGuestPhones, "Owner Manager Host")]
    [InlineData(Permission.MarkArrived, "Owner Manager Host Waiter")]
    [InlineData(Permission.CancelBookings, "Owner Manager Host")]
    [InlineData(Permission.EditMenu, "Owner Manager Chef")]
    [InlineData(Permission.PriceMenu, "Owner Manager")]
    [InlineData(Permission.EditTables, "Owner Manager")]
    [InlineData(Permission.EditSite, "Owner Manager")]
    [InlineData(Permission.EditLook, "Owner")]
    [InlineData(Permission.ManageTeam, "Owner Manager")]
    [InlineData(Permission.SeePeople, "Owner Manager")]
    [InlineData(Permission.EditPeople, "Owner")]
    [InlineData(Permission.SeeDashboard, "Owner Manager")]
    [InlineData(Permission.SeeActivity, "Owner")]
    public void Each_permission_goes_to_these_roles(Permission permission, string roles)
    {
        Assert.Equal(roles.Split(' '), Access.RolesWith(permission));
        Assert.All(Roles.All, role => Assert.Equal(roles.Split(' ').Contains(role), Access.Allows(role, permission)));
    }

    [Fact]
    public void Every_permission_is_in_the_list_above()
    {
        var listed = typeof(AccessTests).GetMethod(nameof(Each_permission_goes_to_these_roles))!
            .GetCustomAttributes(typeof(InlineDataAttribute), false).Cast<InlineDataAttribute>()
            .Select(row => (Permission)row.GetData(null!).Single()[0]);

        Assert.Equal(Enum.GetValues<Permission>(), listed.Order());
    }

    [Fact]
    public void Customers_and_unknown_roles_may_do_nothing_on_the_staff_side()
    {
        Assert.All(Enum.GetValues<Permission>(), permission =>
        {
            Assert.False(Access.Allows(Roles.Customer, permission));
            Assert.False(Access.Allows("Admin", permission));
            Assert.False(Access.Allows("", permission));
        });
    }

    [Fact]
    public void Owners_handle_all_the_staff_and_managers_only_the_crew()
    {
        Assert.Equal(Roles.Staff, Access.TeamRolesFor(Roles.Owner));
        Assert.Equal([Roles.Host, Roles.Chef, Roles.Waiter], Access.TeamRolesFor(Roles.Manager));
        Assert.All([Roles.Host, Roles.Chef, Roles.Waiter, Roles.Customer, "Admin"], role => Assert.Empty(Access.TeamRolesFor(role)));
    }

    [Theory]
    [InlineData(Roles.Owner, "Owner Manager Host Chef Waiter Customer")]
    [InlineData(Roles.Manager, "Host Chef Waiter Customer")]
    [InlineData(Roles.Host, "")]
    [InlineData(Roles.Chef, "")]
    [InlineData(Roles.Waiter, "")]
    [InlineData(Roles.Customer, "")]
    public void Who_can_lock_whom(string role, string lockable)
    {
        Assert.Equal(lockable.Split(' ', StringSplitOptions.RemoveEmptyEntries), Roles.All.Where(theirs => Access.CanLock(role, theirs)));
    }

    [Fact]
    public void Only_owners_make_or_unmake_owners_and_managers()
    {
        // Owners move anyone anywhere.
        Assert.All(Roles.All, from => Assert.All(Roles.All, to => Assert.True(Access.CanMove(Roles.Owner, from, to))));

        // Managers only move people between the crew roles.
        foreach (var from in Roles.All)
        {
            foreach (var to in Roles.All)
            {
                var crew = Roles.Crew.Contains(from) && Roles.Crew.Contains(to);
                Assert.Equal((from, to, crew), (from, to, Access.CanMove(Roles.Manager, from, to)));
            }
        }

        // Nobody else moves anyone.
        Assert.All([Roles.Host, Roles.Chef, Roles.Waiter, Roles.Customer], role =>
            Assert.False(Access.CanMove(role, Roles.Waiter, Roles.Chef)));
    }
}
