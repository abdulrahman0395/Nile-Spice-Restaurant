using NileSpice.Application.Abstractions;
using NileSpice.Application.Abstractions.Identity;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Application.Accounts;
using NileSpice.Domain.Activities;
using NileSpice.Domain.Common;

namespace NileSpice.Application.Messaging;

/// <summary>Adds an entry to the activity history for every request that asks for it, whether it worked or not.</summary>
internal sealed class ActivityBehavior<TRequest, TResponse>(ICurrentUser currentUser, IActivityLog log) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
    where TResponse : Result, IFailable<TResponse>
{
    public async Task<TResponse> Handle(TRequest request, Func<Task<TResponse>> next, CancellationToken cancellationToken)
    {
        if (request is not ITracked tracked) return await next();

        // Read before the handler runs, because signing out forgets who it was.
        var user = currentUser.Id;
        try
        {
            var response = await next();
            await RecordAsync(tracked, response, user);
            return response;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            await RecordAsync(tracked, Result.Failure(AccountErrors.Unknown), user);
            throw;
        }
    }

    private async Task RecordAsync(ITracked tracked, Result result, Guid? user)
    {
        var action = tracked.Describe(result);
        if (action.Email is null && action.UserId is null) action = action with { UserId = user };

        var nobodySignedOut = action is { Kind: ActivityKind.SignOut, UserId: null };
        if (!nobodySignedOut) await log.RecordAsync(action, result);
    }
}
