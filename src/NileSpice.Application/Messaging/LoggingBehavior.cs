using System.Diagnostics;
using Microsoft.Extensions.Logging;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Domain.Common;

namespace NileSpice.Application.Messaging;

/// <summary>Logs names, timings and error codes. Never the request itself, because some requests hold passwords.</summary>
internal sealed class LoggingBehavior<TRequest, TResponse>(ILogger<LoggingBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
    where TResponse : Result, IFailable<TResponse>
{
    public async Task<TResponse> Handle(TRequest request, Func<Task<TResponse>> next, CancellationToken cancellationToken)
    {
        var start = Stopwatch.GetTimestamp();
        var response = await next();
        var elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;

        if (response.IsSuccess)
        {
            logger.LogDebug("{Request} succeeded in {Elapsed:0} ms", typeof(TRequest).Name, elapsed);
        }
        else
        {
            logger.LogInformation("{Request} failed in {Elapsed:0} ms: {Errors}", typeof(TRequest).Name, elapsed,
                string.Join(", ", response.Errors.Select(e => e.Code)));
        }

        return response;
    }
}
