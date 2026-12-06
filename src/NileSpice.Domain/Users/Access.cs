namespace NileSpice.Domain.Users;

/// <summary>Something only some staff may do.</summary>
public enum Permission
{
    /// <summary>The staff home page and the team.</summary>
    SeeStaffPages,

    /// <summary>A day's bookings, each booking and its ticket.</summary>
    SeeBookings,

    /// <summary>The mobile number of whoever booked.</summary>
    SeeGuestPhones,

    MarkArrived,

    /// <summary>Anyone's booking. Customers can always cancel their own.</summary>
    CancelBookings,

    /// <summary>Add and edit dishes, their photos, and the courses.</summary>
    EditMenu,

    /// <summary>Change the price of a dish, or delete one with its ratings.</summary>
    PriceMenu,

    EditTables,

    /// <summary>The texts, hours, story, contact details and words. Photos from links too, since a link can point to any other site.</summary>
    EditSite,

    /// <summary>Name, logo, colors and letters.</summary>
    EditLook,

    /// <summary>Add, edit and remove staff. A manager only does it for <see cref="Roles.Crew"/>.</summary>
    ManageTeam,

    /// <summary>
    /// See every account, lock and open them, and change roles. A manager only locks customers and the crew, and only
    /// moves people between crew roles.
    /// </summary>
    SeePeople,

    /// <summary>Add any account, edit and delete them.</summary>
    EditPeople,

    SeeDashboard,

    /// <summary>Who did what, and when.</summary>
    SeeActivity
}

/// <summary>What each role may do, in one place.</summary>
public static class Access
{
    private static readonly IReadOnlyDictionary<string, IReadOnlySet<Permission>> Granted = new Dictionary<string, IReadOnlySet<Permission>>
    {
        [Roles.Owner] = Enum.GetValues<Permission>().ToHashSet(),
        [Roles.Manager] = Enum.GetValues<Permission>().Except([Permission.EditLook, Permission.EditPeople, Permission.SeeActivity]).ToHashSet(),
        [Roles.Host] = new HashSet<Permission>
        {
            Permission.SeeStaffPages, Permission.SeeBookings, Permission.SeeGuestPhones, Permission.MarkArrived, Permission.CancelBookings
        },
        [Roles.Chef] = new HashSet<Permission> { Permission.SeeStaffPages, Permission.EditMenu },
        [Roles.Waiter] = new HashSet<Permission> { Permission.SeeStaffPages, Permission.SeeBookings, Permission.MarkArrived },
        [Roles.Customer] = new HashSet<Permission>()
    };

    public static bool Allows(string role, Permission permission) => Granted.TryGetValue(role, out var granted) && granted.Contains(permission);

    public static IReadOnlyList<string> RolesWith(Permission permission) => [.. Roles.All.Where(role => Allows(role, permission))];

    /// <summary>The staff roles someone can add, edit and remove on the team.</summary>
    public static IReadOnlyList<string> TeamRolesFor(string role) => role switch
    {
        Roles.Owner => Roles.Staff,
        Roles.Manager => Roles.Crew,
        _ => []
    };

    /// <summary>Whether someone may lock or open an account with this role.</summary>
    public static bool CanLock(string role, string theirs) => role switch
    {
        Roles.Owner => true,
        Roles.Manager => theirs == Roles.Customer || Roles.Crew.Contains(theirs),
        _ => false
    };

    /// <summary>Whether someone may move a person from one role to another. Only owners make or remove owners and managers.</summary>
    public static bool CanMove(string role, string from, string to) => role switch
    {
        Roles.Owner => true,
        Roles.Manager => Roles.Crew.Contains(from) && Roles.Crew.Contains(to),
        _ => false
    };
}
