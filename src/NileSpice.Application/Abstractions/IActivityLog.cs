using NileSpice.Domain.Activities;
using NileSpice.Domain.Common;

namespace NileSpice.Application.Abstractions;

/// <summary>
/// What someone did. With only an email, a mobile number or a user id, the log finds the account.
/// The mobile number is never saved: numbers stay out of the history.
/// </summary>
public sealed record TrackedAction(
    ActivityKind Kind, Guid? UserId = null, string? Email = null, string? Method = null, string? Subject = null, string? Phone = null);

public interface IActivityLog
{
    /// <summary>Never throws: a problem with the history must not stop people from using the site.</summary>
    Task RecordAsync(TrackedAction action, Result result);
}

/// <summary>A request that belongs in the activity history.</summary>
public interface ITracked
{
    TrackedAction Describe(Result result);
}

public static class SignInMethods
{
    public const string Password = "Password";
}
