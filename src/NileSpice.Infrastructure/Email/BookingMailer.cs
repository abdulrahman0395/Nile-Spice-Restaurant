using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NileSpice.Application.Abstractions;

namespace NileSpice.Infrastructure.Email;

/// <summary>Sends the booking emails that are due, every <see cref="EmailOptions.QueueSeconds"/> seconds.</summary>
internal sealed class BookingMailer(
    IServiceScopeFactory scopes, IOptions<EmailOptions> options, TimeProvider clock, ILogger<BookingMailer> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (options.Value.QueueSeconds <= 0) return;

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.Value.QueueSeconds), clock);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<IBookingMail>().SendDueAsync(clock.GetUtcNow(), stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(exception, "Could not send the booking emails");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
