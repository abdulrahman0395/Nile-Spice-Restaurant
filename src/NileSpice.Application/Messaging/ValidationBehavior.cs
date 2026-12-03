using FluentValidation;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Domain.Common;

namespace NileSpice.Application.Messaging;

internal sealed class ValidationBehavior<TRequest, TResponse>(IEnumerable<IValidator<TRequest>> validators) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
    where TResponse : Result, IFailable<TResponse>
{
    public async Task<TResponse> Handle(TRequest request, Func<Task<TResponse>> next, CancellationToken cancellationToken)
    {
        var errors = new List<Error>();
        foreach (var validator in validators)
        {
            var check = await validator.ValidateAsync(request, cancellationToken);
            errors.AddRange(check.Errors.Select(e => new Error(e.ErrorCode, e.PropertyName)));
        }

        return errors.Count == 0 ? await next() : TResponse.FromErrors(errors);
    }
}
