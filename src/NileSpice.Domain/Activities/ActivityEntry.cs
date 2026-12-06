namespace NileSpice.Domain.Activities;

public enum ActivityKind
{
    SignIn,
    SignOut,
    SignUp,
    PasswordChange,
    PasswordResetRequest,
    PasswordReset,
    ConnectLogin,
    DisconnectLogin,
    EditProfile,
    AddDish,
    EditDish,
    DeleteDish,
    RateDish,
    RemoveRating,
    RateRestaurant,
    RemoveRestaurantRating,
    AddCourse,
    EditCourse,
    DeleteCourse,
    AddEmployee,
    EditEmployee,
    DeleteEmployee,
    AddPerson,
    EditPerson,
    ChangeRole,
    LockPerson,
    UnlockPerson,
    DeletePerson,
    EditWelcome,
    EditTopDishes,
    EditStory,
    EditVisit,
    EditHours,
    EditLook,
    EditFooter,
    EditWords,
    AddPlace,
    EditPlace,
    DeletePlace,
    BookTable,
    CancelBooking,
    MarkArrived,
    AccessDenied
}

/// <summary>One line of the activity history. Never holds passwords or secret links.</summary>
public sealed class ActivityEntry
{
    public const int MaxTextLength = 256;
    public const int MaxShortLength = 64;

    // For the database.
    private ActivityEntry()
    {
    }

    public long Id { get; private set; }

    public DateTimeOffset At { get; private set; }

    public ActivityKind Kind { get; private set; }

    public bool Succeeded { get; private set; }

    /// <summary>Kept after the account is deleted, so the history stays complete.</summary>
    public Guid? UserId { get; private set; }

    /// <summary>The email at that moment. For a failed sign-in, the email that was tried.</summary>
    public string? Email { get; private set; }

    /// <summary>How the person signed in: "Password", or the provider's name.</summary>
    public string? Method { get; private set; }

    /// <summary>What it was done to, for example a dish name.</summary>
    public string? Subject { get; private set; }

    /// <summary>The error code, when it failed.</summary>
    public string? Reason { get; private set; }

    public string? IpAddress { get; private set; }

    public string? Device { get; private set; }

    public static ActivityEntry Create(
        DateTimeOffset at, ActivityKind kind, string? reason, Guid? userId, string? email, string? method, string? subject, string? ipAddress, string? device) => new()
    {
        At = at.ToUniversalTime(),
        Kind = kind,
        Succeeded = reason is null,
        UserId = userId,
        Email = Cut(email, MaxTextLength),
        Method = Cut(method, MaxShortLength),
        Subject = Cut(subject, MaxTextLength),
        Reason = Cut(reason, MaxShortLength),
        IpAddress = Cut(ipAddress, MaxShortLength),
        Device = Cut(device, MaxShortLength)
    };

    private static string? Cut(string? text, int length)
    {
        var trimmed = text?.Trim();
        return trimmed?.Length > length ? trimmed[..length] : trimmed;
    }
}
