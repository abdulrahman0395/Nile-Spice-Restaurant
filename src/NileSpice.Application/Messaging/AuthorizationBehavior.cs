using System.Reflection;
using NileSpice.Application.Abstractions.Identity;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Domain.Common;

namespace NileSpice.Application.Messaging;

/// <summary>Marks a request that only signed-in people may send. With roles, the sender needs one of them.</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class RequireSignInAttribute(params string[] roles) : Attribute
{
    public IReadOnlyList<string> Roles { get; } = roles;
}

/// <summary>Second lock behind the one on the controllers: the rule travels with the request.</summary>
internal sealed class AuthorizationBehavior<TRequest, TResponse>(ICurrentUser currentUser) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
    where TResponse : Result, IFailable<TResponse>
{
    private static readonly RequireSignInAttribute? Rule = typeof(TRequest).GetCustomAttribute<RequireSignInAttribute>();

    public Task<TResponse> Handle(TRequest request, Func<Task<TResponse>> next, CancellationToken cancellationToken)
    {
        if (Rule is null) return next();

        var allowed = currentUser.Id is not null && (Rule.Roles.Count == 0 || Rule.Roles.Any(currentUser.IsInRole));
        return allowed ? next() : Task.FromResult(TResponse.FromErrors([Error.Forbidden("forbidden")]));
    }
}
