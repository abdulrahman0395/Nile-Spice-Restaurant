using NileSpice.Application.Abstractions;
using NileSpice.Application.Abstractions.Identity;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Application.Accounts;
using NileSpice.Application.Messaging;
using NileSpice.Domain.Activities;
using NileSpice.Domain.Common;
using NileSpice.Domain.Restaurant;
using NileSpice.Domain.Users;

namespace NileSpice.Application.Dashboard;

[RequireSignIn(Permission.SeeDashboard)]
public sealed record GetDashboardQuery(int ChartDays, int RecentCount, int LatestPeople) : IQuery<DashboardSummary>;

[RequireSignIn(Permission.SeePeople)]
public sealed record ListUsersQuery(UserFilter Filter, int Page) : IQuery<PagedList<UserSummary>>;

[RequireSignIn(Permission.SeePeople)]
public sealed record GetUserActivityQuery(Guid UserId, int Page) : IQuery<UserActivity>;

[RequireSignIn(Permission.SeeActivity)]
public sealed record ListActivityQuery(ActivityFilter Filter, int Page) : IQuery<PagedList<ActivityDto>>;

internal static class Paging
{
    public const int Size = 25;
    private const int LastPage = 1_000_000;

    public static int Number(int page) => Math.Clamp(page, 1, LastPage);
}

internal sealed class GetDashboardHandler(IDashboardReader reader, TimeProvider clock, ICurrentUser me) : IRequestHandler<GetDashboardQuery, Result<DashboardSummary>>
{
    private const int DaysInAWeek = 7;

    public async Task<Result<DashboardSummary>> Handle(GetDashboardQuery request, CancellationToken cancellationToken)
    {
        var today = CairoTime.DateOf(clock.GetUtcNow());
        var firstDay = today.AddDays(1 - request.ChartDays);

        var users = await reader.CountUsersAsync(cancellationToken);
        var recent = me.Can(Permission.SeeActivity) ? await reader.ListActivityAsync(new ActivityFilter(), 1, request.RecentCount, cancellationToken) : null;
        var latest = await reader.ListActivityAsync(new ActivityFilter(Kinds: [ActivityKind.SignUp], Succeeded: true), 1, request.LatestPeople, cancellationToken);

        var signIns = Count(await reader.ListAttemptsAsync(ActivityKind.SignIn, CairoTime.StartOf(firstDay), cancellationToken));
        var signUps = await reader.ListAttemptsAsync(ActivityKind.SignUp, CairoTime.StartOf(firstDay), cancellationToken);
        var registered = Count(signUps.Where(a => a.Succeeded));
        var registrations = new Registrations(registered[^1].Total, registered.TakeLast(DaysInAWeek).Sum(d => d.Total), registered, latest.Items);

        var last = signIns[^1];
        return new DashboardSummary(users, registrations, last.Password + last.Google, last.Failed, signIns, recent?.Items);

        List<DayCount> Count(IEnumerable<Attempt> attempts)
        {
            var byDay = attempts.ToLookup(a => CairoTime.DateOf(a.At));
            return [.. Enumerable.Range(0, request.ChartDays).Select(i => firstDay.AddDays(i)).Select(date => CountDay(date, byDay[date]))];
        }
    }

    private static DayCount CountDay(DateOnly date, IEnumerable<Attempt> attempts)
    {
        var (password, google, failed) = (0, 0, 0);
        foreach (var attempt in attempts)
        {
            if (!attempt.Succeeded) failed++;
            else if (attempt.Method == SignInMethods.Password) password++;
            else google++;
        }

        return new DayCount(date, password, google, failed);
    }
}

internal sealed class ListUsersHandler(IDashboardReader reader) : IRequestHandler<ListUsersQuery, Result<PagedList<UserSummary>>>
{
    public async Task<Result<PagedList<UserSummary>>> Handle(ListUsersQuery request, CancellationToken cancellationToken) =>
        await reader.ListUsersAsync(request.Filter, Paging.Number(request.Page), Paging.Size, cancellationToken);
}

internal sealed class GetUserActivityHandler(IDashboardReader reader, ICurrentUser me) : IRequestHandler<GetUserActivityQuery, Result<UserActivity>>
{
    public async Task<Result<UserActivity>> Handle(GetUserActivityQuery request, CancellationToken cancellationToken)
    {
        var person = await reader.FindUserAsync(request.UserId, cancellationToken);
        if (person is null) return AccountErrors.NotFound;

        // Who did what is for owners only. Managers still see the account, to lock it or change its role.
        if (!me.Can(Permission.SeeActivity)) return new UserActivity(person, null);

        var filter = new ActivityFilter(UserId: request.UserId);
        return new UserActivity(person, await reader.ListActivityAsync(filter, Paging.Number(request.Page), Paging.Size, cancellationToken));
    }
}

internal sealed class ListActivityHandler(IDashboardReader reader) : IRequestHandler<ListActivityQuery, Result<PagedList<ActivityDto>>>
{
    public async Task<Result<PagedList<ActivityDto>>> Handle(ListActivityQuery request, CancellationToken cancellationToken) =>
        await reader.ListActivityAsync(request.Filter, Paging.Number(request.Page), Paging.Size, cancellationToken);
}
