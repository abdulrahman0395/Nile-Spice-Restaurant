using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using NileSpice.Application.Abstractions.Identity;

namespace NileSpice.Infrastructure.Identity;

/// <summary>Puts the name and photo in the cookie, so every page can show them without asking the database.</summary>
internal sealed class AccountClaims(UserManager<ApplicationUser> users, RoleManager<IdentityRole<Guid>> roles, IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<ApplicationUser, IdentityRole<Guid>>(users, roles, options)
{
    // Browsers send the cookie with every request, so a very long link stays out of it.
    private const int MaxPhotoLength = 500;

    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        identity.AddClaim(new Claim(AccountClaimTypes.FullName, user.FullName));
        if (user.Photo is { Length: > 0 and <= MaxPhotoLength }) identity.AddClaim(new Claim(AccountClaimTypes.Photo, user.Photo));
        return identity;
    }
}
