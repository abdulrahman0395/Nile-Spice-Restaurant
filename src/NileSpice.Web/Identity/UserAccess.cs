using System.Security.Claims;
using NileSpice.Domain.Users;

namespace NileSpice.Web;

public static class UserAccess
{
    /// <summary>For pages, which show only what the person may do. The requests check again.</summary>
    public static bool Can(this ClaimsPrincipal user, Permission permission) => Access.RolesWith(permission).Any(user.IsInRole);

    public static string? Role(this ClaimsPrincipal user) => Roles.All.FirstOrDefault(user.IsInRole);
}
