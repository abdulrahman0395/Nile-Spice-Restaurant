using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NileSpice.Application.Abstractions;
using NileSpice.Domain.Activities;
using NileSpice.Domain.Common;
using NileSpice.Infrastructure.Persistence;

namespace NileSpice.Infrastructure.Activities;

internal sealed class ActivityLog(IServiceScopeFactory scopes, IHttpContextAccessor http, TimeProvider clock, ILogger<ActivityLog> logger) : IActivityLog
{
    public async Task RecordAsync(TrackedAction action, Result result)
    {
        try
        {
            // Its own database connection, so it can't save or lose anything the request itself is working on.
            await using var scope = scopes.CreateAsyncScope();
            await SaveAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(), action, result);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Could not save {Kind} in the activity history", action.Kind.ToString());
        }
    }

    private async Task SaveAsync(AppDbContext db, TrackedAction action, Result result)
    {
        var (userId, email) = await FindPersonAsync(db, action);
        var context = http.HttpContext;
        var entry = ActivityEntry.Create(
            clock.GetUtcNow(), action.Kind, result.Errors.FirstOrDefault()?.Code, userId, email, action.Method, action.Subject,
            AddressOf(context), DeviceName.From(context?.Request.Headers.UserAgent));

        db.Activities.Add(entry);
        await db.SaveChangesAsync();

        if (entry is { Succeeded: true, Kind: ActivityKind.SignIn or ActivityKind.SignUp })
        {
            await db.Users.Where(u => u.Id == userId).ExecuteUpdateAsync(set => set.SetProperty(u => u.LastSignInAt, entry.At));
        }

        // Emails and names stay out of the log files. They are in the database, where only admins can see them.
        var level = entry.Succeeded ? LogLevel.Information : LogLevel.Warning;
        logger.Log(level, "{Kind} {Outcome}: user {UserId}, {Method}, {IpAddress}, {Device}",
            entry.Kind.ToString(), entry.Reason ?? "worked", entry.UserId?.ToString(), entry.Method, entry.IpAddress, entry.Device);
    }

    private static async Task<(Guid? UserId, string? Email)> FindPersonAsync(AppDbContext db, TrackedAction action)
    {
        var email = action.Email?.Trim();
        if (action.UserId is null && email is null && action.Phone is null) return (null, null);

        var normalized = email?.ToUpperInvariant();
        var people = action.UserId is { } id
            ? db.Users.Where(u => u.Id == id)
            : action.Phone is { } phone
                ? db.Users.Where(u => u.PhoneNumber == phone)
                : db.Users.Where(u => u.NormalizedEmail == normalized);
        var person = await people.Select(u => new { u.Id, u.Email }).FirstOrDefaultAsync();
        return (person?.Id ?? action.UserId, person?.Email ?? email);
    }

    private static string? AddressOf(HttpContext? context)
    {
        var address = context?.Connection.RemoteIpAddress;
        return (address is { IsIPv4MappedToIPv6: true } ? address.MapToIPv4() : address)?.ToString();
    }
}
