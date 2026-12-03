using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NileSpice.Infrastructure.Persistence;

namespace NileSpice.Infrastructure.Activities;

public sealed class ActivityOptions
{
    /// <summary>How long the history is kept. 0 keeps it forever.</summary>
    public int KeepDays { get; set; } = 365;
}

/// <summary>Deletes old history once a day.</summary>
internal sealed class ActivityCleanup(
    IServiceScopeFactory scopes, IOptions<ActivityOptions> options, TimeProvider clock, ILogger<ActivityCleanup> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (options.Value.KeepDays <= 0) return;

        using var timer = new PeriodicTimer(TimeSpan.FromDays(1), clock);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var oldest = clock.GetUtcNow().AddDays(-options.Value.KeepDays);
                var deleted = await scope.ServiceProvider.GetRequiredService<AppDbContext>()
                    .Activities.Where(a => a.At < oldest).ExecuteDeleteAsync(stoppingToken);
                if (deleted > 0) logger.LogInformation("Deleted {Count} old activity entries", deleted);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(exception, "Could not delete old activity entries");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
