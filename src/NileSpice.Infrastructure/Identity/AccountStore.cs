using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using NileSpice.Infrastructure.Persistence;

namespace NileSpice.Infrastructure.Identity;

/// <summary>
/// An id that isn't a Guid finds nobody. Sign-in cookies from before accounts had Guid ids carry a number, and with this they
/// sign their holder out instead of breaking every page.
/// </summary>
internal sealed class AccountStore(AppDbContext db, IdentityErrorDescriber? describer = null)
    : UserStore<ApplicationUser, IdentityRole<Guid>, AppDbContext, Guid>(db, describer)
{
    public override Guid ConvertIdFromString(string? id) => Guid.TryParse(id, out var value) ? value : Guid.Empty;
}
