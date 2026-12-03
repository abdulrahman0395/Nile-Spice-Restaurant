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

/// <summary>
/// Second lock behind the one on the controllers: the rule travels with the request. Nothing can be changed from a session
/// that has ended, not even in the minute before its cookie stops working.
/// </summary>
internal sealed class AuthorizationBehavior<TRequest, TResponse>(ICurrentUser currentUser, ISignInService signIn) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
    where TResponse : Result, IFailable<TResponse>
{
    private static readonly RequireSignInAttribute? Rule = typeof(TRequest).GetCustomAttribute<RequireSignInAttribute>();
    private static readonly bool OnlyReads = typeof(TRequest).GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IQuery<>));

    public async Task<TResponse> Handle(TRequest request, Func<Task<TResponse>> next, CancellationToken cancellationToken)
    {
        if (Rule is null) return await next();

        var allowed = currentUser.Id is not null && (Rule.Roles.Count == 0 || Rule.Roles.Any(currentUser.IsInRole));
        if (allowed && !OnlyReads) allowed = await signIn.IsSessionGoodAsync(cancellationToken);
        return allowed ? await next() : TResponse.FromErrors([Error.Forbidden("forbidden")]);
    }
}
