using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NileSpice.Application.Abstractions.Identity;
using NileSpice.Domain.Users;
using NileSpice.Infrastructure.Identity;
using NileSpice.Infrastructure.Site;

namespace NileSpice.Infrastructure.Persistence;

/// <summary>Gets the database ready before the site accepts visitors.</summary>
public sealed class DatabaseInitializer(
    AppDbContext db,
    RoleManager<IdentityRole<Guid>> roles,
    IPasswordHasher<ApplicationUser> hasher,
    IUserAccounts accounts,
    SiteContentStore site,
    IOptions<DatabaseOptions> options,
    IOptions<FirstAdminOptions> firstAdmin,
    ILogger<DatabaseInitializer> logger)
{
    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        await UpdateSchemaAsync(cancellationToken);
        await EnsureRolesAsync();
        await HashOldPasswordsAsync(cancellationToken);

        // Counted before the first admin is made, so the sample people join them.
        var isNew = !await db.Users.AnyAsync(cancellationToken);
        await EnsureAdminAsync(cancellationToken);
        if (options.Value.SeedDemoData) await DemoData.SeedAsync(db, accounts, isNew, cancellationToken);
        await site.LoadAsync(cancellationToken);
    }

    private async Task UpdateSchemaAsync(CancellationToken cancellationToken)
    {
        var missing = (await db.Database.GetPendingMigrationsAsync(cancellationToken)).ToList();
        if (missing.Count == 0) return;

        if (!options.Value.MigrateOnStartup)
        {
            throw new InvalidOperationException("The database is out of date. Run 'dotnet ef database update' first (see README.md).");
        }

        await db.Database.MigrateAsync(cancellationToken);
        logger.LogInformation("Updated the database: {Updates}", string.Join(", ", missing));
    }

    private async Task EnsureRolesAsync()
    {
        foreach (var role in Roles.All)
        {
            if (!await roles.RoleExistsAsync(role)) await roles.CreateAsync(new IdentityRole<Guid>(role));
        }
    }

    /// <summary>
    /// Finishes the move from the old site, which stored passwords as plain text. The migration marks
    /// them with a prefix because SQL can't make Identity hashes; here each one becomes a real hash.
    /// </summary>
    private async Task HashOldPasswordsAsync(CancellationToken cancellationToken)
    {
        var old = await db.Users
            .Where(u => u.PasswordHash != null && u.PasswordHash.StartsWith(LegacyPasswords.Prefix))
            .ToListAsync(cancellationToken);
        if (old.Count == 0) return;

        foreach (var user in old)
        {
            user.PasswordHash = hasher.HashPassword(user, user.PasswordHash![LegacyPasswords.Prefix.Length..]);
        }

        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Hashed {Count} old plain-text passwords", old.Count);
    }

    private async Task EnsureAdminAsync(CancellationToken cancellationToken)
    {
        var admin = firstAdmin.Value;
        if (string.IsNullOrWhiteSpace(admin.Email) || string.IsNullOrEmpty(admin.Password)) return;
        if (await accounts.CountInRoleAsync(Roles.Owner, cancellationToken) > 0) return;

        var created = await accounts.CreateAsync(
            new NewUser(admin.FullName, admin.Email, null, null, Roles.Owner), admin.Password, cancellationToken);
        if (created.IsFailure)
        {
            logger.LogError("Could not create the first owner: {Errors}", string.Join(", ", created.Errors.Select(e => e.Code)));
        }
    }
}

internal static class LegacyPasswords
{
    public const string Prefix = "LEGACY:";
}
