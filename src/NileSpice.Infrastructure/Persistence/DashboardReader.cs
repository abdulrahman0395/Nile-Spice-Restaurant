using Microsoft.EntityFrameworkCore;
using NileSpice.Application.Abstractions;
using NileSpice.Application.Dashboard;
using NileSpice.Domain.Activities;
using NileSpice.Infrastructure.Identity;

namespace NileSpice.Infrastructure.Persistence;

internal sealed class DashboardReader(AppDbContext db, TimeProvider clock) : IDashboardReader
{
    public async Task<UserTotals> CountUsersAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        return new UserTotals(
            await db.Users.CountAsync(cancellationToken),
            await db.Users.CountAsync(u => db.UserLogins.Any(l => l.UserId == u.Id && l.LoginProvider == ExternalProviders.Google), cancellationToken),
            await db.Users.CountAsync(u => u.LockoutEnd > now, cancellationToken));
    }

    public async Task<PagedList<UserSummary>> ListUsersAsync(UserFilter filter, int page, int pageSize, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var users = db.Users.AsNoTracking();

        if (filter.Search?.Trim() is { Length: > 0 } search) users = users.Where(u => u.FullName.Contains(search) || u.Email!.Contains(search));
        if (filter.Status == UserStatus.Locked) users = users.Where(u => u.LockoutEnd > now);
        if (filter.JoinedSince is { } since) users = users.Where(u => u.CreatedAt >= since);
        if (!string.IsNullOrEmpty(filter.Role))
        {
            users = users.Where(u => db.UserRoles.Any(l => l.UserId == u.Id && db.Roles.Any(r => r.Id == l.RoleId && r.Name == filter.Role)));
        }

        if (filter.Method == SignInMethods.Password) users = users.Where(u => u.PasswordHash != null);
        else if (!string.IsNullOrEmpty(filter.Method)) users = users.Where(u => db.UserLogins.Any(l => l.UserId == u.Id && l.LoginProvider == filter.Method));

        var total = await users.CountAsync(cancellationToken);
        page = Math.Min(page, PagedList<UserSummary>.CountPages(total, pageSize));
        var ordered = filter.NewestFirst ? users.OrderByDescending(u => u.CreatedAt) : users.OrderByDescending(u => u.LastSignInAt);
        var found = await ordered.ThenByDescending(u => u.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return new PagedList<UserSummary>(await SummarizeAsync(found, cancellationToken), page, pageSize, total);
    }

    public async Task<UserSummary?> FindUserAsync(Guid id, CancellationToken cancellationToken)
    {
        var user = await db.Users.AsNoTracking().Where(u => u.Id == id).ToListAsync(cancellationToken);
        return (await SummarizeAsync(user, cancellationToken)).SingleOrDefault();
    }

    public async Task<PagedList<ActivityDto>> ListActivityAsync(ActivityFilter filter, int page, int pageSize, CancellationToken cancellationToken)
    {
        var entries = db.Activities.AsNoTracking();

        if (filter.UserId is { } userId) entries = entries.Where(a => a.UserId == userId);
        if (filter.Kinds is { } kinds) entries = entries.Where(a => kinds.Contains(a.Kind));
        if (filter.Succeeded is { } succeeded) entries = entries.Where(a => a.Succeeded == succeeded);
        if (filter.Since is { } since) entries = entries.Where(a => a.At >= since);
        if (filter.Search?.Trim() is { Length: > 0 } search)
        {
            entries = entries.Where(a => a.Email!.Contains(search) || a.Subject!.Contains(search)
                || db.Users.Any(u => u.Id == a.UserId && u.FullName.Contains(search)));
        }

        var total = await entries.CountAsync(cancellationToken);
        page = Math.Min(page, PagedList<ActivityDto>.CountPages(total, pageSize));
        var found = await entries.OrderByDescending(a => a.Id).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(a => new ActivityDto(
                a.At, a.Kind, a.Succeeded, a.UserId, db.Users.Where(u => u.Id == a.UserId).Select(u => u.FullName).FirstOrDefault(), a.Email,
                a.Method, a.Subject, a.Reason, a.IpAddress, a.Device))
            .ToListAsync(cancellationToken);
        return new PagedList<ActivityDto>(found, page, pageSize, total);
    }

    public async Task<IReadOnlyList<Attempt>> ListAttemptsAsync(ActivityKind kind, DateTimeOffset since, CancellationToken cancellationToken) =>
        await db.Activities.Where(a => a.Kind == kind && a.At >= since)
            .Select(a => new Attempt(a.At, a.Method, a.Succeeded)).ToListAsync(cancellationToken);

    private async Task<IReadOnlyList<UserSummary>> SummarizeAsync(IReadOnlyList<ApplicationUser> users, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var ids = users.Select(u => u.Id).ToList();
        var roles = (await (from link in db.UserRoles
                            join role in db.Roles on link.RoleId equals role.Id
                            where ids.Contains(link.UserId)
                            select new { link.UserId, role.Name }).ToListAsync(cancellationToken)).ToLookup(r => r.UserId, r => r.Name ?? "");
        var logins = (await db.UserLogins.Where(l => ids.Contains(l.UserId)).Select(l => new { l.UserId, l.LoginProvider })
            .ToListAsync(cancellationToken)).ToLookup(l => l.UserId, l => l.LoginProvider);

        return [.. users.Select(u => new UserSummary(
            u.ToDto(), roles[u.Id].FirstOrDefault() ?? "", [.. logins[u.Id].Distinct()], u.CreatedAt, u.LastSignInAt, u.LockoutEnd > now))];
    }
}
