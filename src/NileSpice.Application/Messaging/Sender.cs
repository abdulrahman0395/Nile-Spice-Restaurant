using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Domain.Common;

namespace NileSpice.Application.Messaging;

internal sealed class Sender(IServiceProvider services) : ISender
{
    private static readonly ConcurrentDictionary<Type, object> Dispatchers = new();

    public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken)
        where TResponse : Result, IFailable<TResponse>
    {
        var dispatcher = (Dispatcher<TResponse>)Dispatchers.GetOrAdd(request.GetType(), type =>
            Activator.CreateInstance(typeof(Dispatcher<,>).MakeGenericType(type, typeof(TResponse)))!);

        return dispatcher.Dispatch(request, services, cancellationToken);
    }

    private abstract class Dispatcher<TResponse> where TResponse : Result, IFailable<TResponse>
    {
        public abstract Task<TResponse> Dispatch(IRequest<TResponse> request, IServiceProvider services, CancellationToken cancellationToken);
    }

    private sealed class Dispatcher<TRequest, TResponse> : Dispatcher<TResponse>
        where TRequest : IRequest<TResponse>
        where TResponse : Result, IFailable<TResponse>
    {
        public override Task<TResponse> Dispatch(IRequest<TResponse> request, IServiceProvider services, CancellationToken cancellationToken)
        {
            var typed = (TRequest)request;

            // The handler is only built once every behavior has let the request through.
            Func<Task<TResponse>> next = () =>
                services.GetRequiredService<IRequestHandler<TRequest, TResponse>>().Handle(typed, cancellationToken);

            foreach (var behavior in services.GetServices<IPipelineBehavior<TRequest, TResponse>>().Reverse())
            {
                var inner = next;
                next = () => behavior.Handle(typed, inner, cancellationToken);
            }

            return next();
        }
    }
}
