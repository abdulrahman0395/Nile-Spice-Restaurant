using System.Security.Claims;
using NileSpice.Application.Abstractions.Identity;
using NileSpice.Domain.Users;

namespace NileSpice.Web.Identity;

internal sealed class CurrentUser(IHttpContextAccessor http) : ICurrentUser
{
    private ClaimsPrincipal? User => http.HttpContext?.User;

    public Guid? Id => Guid.TryParse(User?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    public string? FullName => User?.FindFirstValue(AccountClaimTypes.FullName);

    public string? Photo => User?.FindFirstValue(AccountClaimTypes.Photo);

    public bool IsInRole(string role) => User?.IsInRole(role) ?? false;
}

/// <summary>Each <see cref="Permission"/> is a policy too, under its own name.</summary>
public static class Policies
{
    public const string Customer = "Customer";
}
