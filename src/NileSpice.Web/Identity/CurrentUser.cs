using System.Security.Claims;
using NileSpice.Application.Abstractions.Identity;

namespace NileSpice.Web.Identity;

internal sealed class CurrentUser(IHttpContextAccessor http) : ICurrentUser
{
    private ClaimsPrincipal? User => http.HttpContext?.User;

    public int? Id => int.TryParse(User?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    public string? FullName => User?.FindFirstValue(AccountClaimTypes.FullName);

    public string? Photo => User?.FindFirstValue(AccountClaimTypes.Photo);

    public bool IsInRole(string role) => User?.IsInRole(role) ?? false;
}

public static class Policies
{
    public const string Admin = "Admin";
    public const string Staff = "Staff";
    public const string Customer = "Customer";
}
