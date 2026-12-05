using NileSpice.Application.Dashboard;
using NileSpice.Domain.Activities;
using NileSpice.Domain.Restaurant;
using NileSpice.Domain.Users;

namespace NileSpice.Web.Models;

/// <summary>What the admin picked above the user list. Comes from the page address, so a filtered list can be bookmarked.</summary>
public sealed class UserFilterForm
{
    public const string Locked = "locked";
    public const string New = "new";
    public const string Newest = "newest";
    public const int NewDays = 7;

    public string? Q { get; set; }

    public string? Method { get; set; }

    public string? Role { get; set; }

    public string? Status { get; set; }

    public string? Sort { get; set; }

    public UserFilter ToFilter(DateOnly today) => new(
        Q, Method, Roles.All.Contains(Role) ? Role : null,
        Status == Locked ? UserStatus.Locked : UserStatus.Any,
        Status == New ? CairoTime.StartOf(today.AddDays(1 - NewDays)) : null,
        Sort == Newest);

    public Dictionary<string, string?> ToQuery() => new() { ["q"] = Q, ["method"] = Method, ["role"] = Role, ["status"] = Status, ["sort"] = Sort };
}

public sealed class ActivityFilterForm
{
    public static readonly IReadOnlyDictionary<string, ActivityKind[]> Groups = new Dictionary<string, ActivityKind[]>
    {
        ["sign-ins"] = [ActivityKind.SignIn, ActivityKind.SignOut],
        ["sign-ups"] = [ActivityKind.SignUp],
        ["accounts"] =
        [
            ActivityKind.SignUp, ActivityKind.PasswordChange, ActivityKind.PasswordResetRequest, ActivityKind.PasswordReset,
            ActivityKind.ConnectLogin, ActivityKind.DisconnectLogin, ActivityKind.EditProfile,
            ActivityKind.AddPerson, ActivityKind.EditPerson, ActivityKind.ChangeRole, ActivityKind.LockPerson, ActivityKind.UnlockPerson, ActivityKind.DeletePerson
        ],
        ["menu"] =
        [
            ActivityKind.AddDish, ActivityKind.EditDish, ActivityKind.DeleteDish,
            ActivityKind.AddCourse, ActivityKind.EditCourse, ActivityKind.DeleteCourse
        ],
        ["ratings"] =
        [
            ActivityKind.RateDish, ActivityKind.RemoveRating,
            ActivityKind.RateRestaurant, ActivityKind.RemoveRestaurantRating
        ],
        ["team"] = [ActivityKind.AddEmployee, ActivityKind.EditEmployee, ActivityKind.DeleteEmployee],
        ["bookings"] = [ActivityKind.BookTable, ActivityKind.CancelBooking, ActivityKind.MarkArrived],
        ["site"] =
        [
            ActivityKind.EditWelcome, ActivityKind.EditTopDishes, ActivityKind.EditStory, ActivityKind.EditVisit,
            ActivityKind.EditHours, ActivityKind.EditLook, ActivityKind.EditFooter, ActivityKind.EditWords,
            ActivityKind.AddPlace, ActivityKind.EditPlace, ActivityKind.DeletePlace
        ],
        ["blocked"] = [ActivityKind.AccessDenied]
    };

    /// <summary>How many days back, counting today. Empty means all of them.</summary>
    public int? Days { get; set; }

    public string? What { get; set; }

    public string? Result { get; set; }

    public string? Q { get; set; }

    public ActivityFilter ToFilter(DateOnly today) => new(
        Q,
        What is not null && Groups.TryGetValue(What, out var kinds) ? kinds : null,
        Result switch { "worked" => true, "failed" => false, _ => null },
        Days is > 0 and <= 365 ? CairoTime.StartOf(today.AddDays(1 - Days.Value)) : null);

    public Dictionary<string, string?> ToQuery() => new() { ["days"] = Days?.ToString(), ["what"] = What, ["result"] = Result, ["q"] = Q };
}

/// <summary>A chart with one column for each day. Without failures it only counts what worked.</summary>
public sealed record DayChart(IReadOnlyList<DayCount> Days, string EmptyText, bool ShowsFailed);

public sealed record UsersPage(PagedList<UserSummary> List, UserFilterForm Filter);

public sealed record ActivityPage(PagedList<ActivityDto> List, ActivityFilterForm Filter);

public sealed record PagerModel(int Page, int PageCount, string Path, Dictionary<string, string?> Query);
