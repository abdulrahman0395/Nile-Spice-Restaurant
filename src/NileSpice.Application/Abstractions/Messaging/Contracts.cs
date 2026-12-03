using NileSpice.Domain.Common;

namespace NileSpice.Application.Abstractions.Messaging;

public interface IRequest<TResponse> where TResponse : Result, IFailable<TResponse>;

/// <summary>CQRS: a command changes something.</summary>
public interface ICommand : IRequest<Result>;

public interface ICommand<T> : IRequest<Result<T>>;

/// <summary>CQRS: a query only reads.</summary>
public interface IQuery<T> : IRequest<Result<T>>;

public interface IRequestHandler<in TRequest, TResponse>
    where TRequest : IRequest<TResponse>
    where TResponse : Result, IFailable<TResponse>
{
    Task<TResponse> Handle(TRequest request, CancellationToken cancellationToken);
}

/// <summary>Chain of responsibility: each behavior wraps the handler and decides whether to call the next step.</summary>
public interface IPipelineBehavior<in TRequest, TResponse>
    where TRequest : IRequest<TResponse>
    where TResponse : Result, IFailable<TResponse>
{
    Task<TResponse> Handle(TRequest request, Func<Task<TResponse>> next, CancellationToken cancellationToken);
}

/// <summary>Mediator: controllers send requests here and never call a handler directly.</summary>
public interface ISender
{
    Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
        where TResponse : Result, IFailable<TResponse>;
}
