using NileSpice.Application.Abstractions.Identity;
using NileSpice.Domain.Activities;

namespace NileSpice.Application.Dashboard;

/// <summary>One page of a long list.</summary>
public sealed record PagedList<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total)
{
    public int PageCount => CountPages(Total, PageSize);

    public static int CountPages(int total, int pageSize) => Math.Max(1, (total + pageSize - 1) / pageSize);
}

public sealed record UserSummary(
    UserDto User, string Role, IReadOnlyList<string> Providers, DateTimeOffset? JoinedAt, DateTimeOffset? LastSignInAt, bool IsLocked);

/// <summary><see cref="UserName"/> is null when no account (or no longer an account) is behind the entry.</summary>
public sealed record ActivityDto(
    DateTimeOffset At, ActivityKind Kind, bool Succeeded, Guid? UserId, string? UserName, string? Email,
    string? Method, string? Subject, string? Reason, string? IpAddress, string? Device);

public enum UserStatus
{
    Any,
    Locked
}

/// <summary><see cref="Method"/> is "Password" or a provider's name. Empty filters match everyone.</summary>
public sealed record UserFilter(string? Search = null, string? Method = null, string? Role = null, UserStatus Status = UserStatus.Any,
    DateTimeOffset? JoinedSince = null, bool NewestFirst = false);

public sealed record ActivityFilter(
    string? Search = null, IReadOnlyList<ActivityKind>? Kinds = null, bool? Succeeded = null, DateTimeOffset? Since = null, Guid? UserId = null);

public sealed record UserTotals(int All, int WithGoogle, int Locked);

/// <summary>One try to sign in or register.</summary>
public sealed record Attempt(DateTimeOffset At, string? Method, bool Succeeded);

public sealed record DayCount(DateOnly Date, int Password, int Google, int Failed)
{
    public int Total => Password + Google + Failed;
}

/// <summary>People who made their own account. Accounts an admin added don't count.</summary>
public sealed record Registrations(int Today, int ThisWeek, IReadOnlyList<DayCount> Days, IReadOnlyList<ActivityDto> Latest);

/// <param name="Recent">Null for those who may not see who did what.</param>
public sealed record DashboardSummary(
    UserTotals Users, Registrations Registrations, int SignInsToday, int FailedToday, IReadOnlyList<DayCount> SignIns, IReadOnlyList<ActivityDto>? Recent);

/// <param name="History">Null for those who may not see who did what.</param>
public sealed record UserActivity(UserSummary Person, PagedList<ActivityDto>? History);

/// <summary>Reads for the dashboard. The database does the counting and the paging.</summary>
public interface IDashboardReader
{
    Task<UserTotals> CountUsersAsync(CancellationToken cancellationToken);

    Task<PagedList<UserSummary>> ListUsersAsync(UserFilter filter, int page, int pageSize, CancellationToken cancellationToken);

    Task<UserSummary?> FindUserAsync(Guid id, CancellationToken cancellationToken);

    Task<PagedList<ActivityDto>> ListActivityAsync(ActivityFilter filter, int page, int pageSize, CancellationToken cancellationToken);

    Task<IReadOnlyList<Attempt>> ListAttemptsAsync(ActivityKind kind, DateTimeOffset since, CancellationToken cancellationToken);
}
