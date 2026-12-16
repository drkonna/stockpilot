using Microsoft.Extensions.Options;

namespace StockPilot.Api.Services.Auth;

// Thin on purpose, like LowStockMonitor: it only decides WHEN to purge.
// WHAT a purge deletes lives in RefreshTokenPurger (and is tested there).
public class RefreshTokenPurgeService(
    IServiceScopeFactory scopeFactory,
    IOptions<RefreshTokenPurgeOptions> options,
    ILogger<RefreshTokenPurgeService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(options.Value.IntervalHours));

        try
        {
            // Once right away (every Render wake-up is a startup), then once per tick.
            do
            {
                await PurgeOnceAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown.
        }
    }

    private async Task PurgeOnceAsync(CancellationToken ct)
    {
        try
        {
            // The service is a singleton; the purger and AppDbContext are scoped: one scope per run.
            await using var scope = scopeFactory.CreateAsyncScope();
            var purger = scope.ServiceProvider.GetRequiredService<RefreshTokenPurger>();
            var deleted = await purger.PurgeAsync(ct);

            logger.LogInformation(
                "Refresh-token purge: {Deleted} row(s) deleted (expired more than {Days} day(s) ago).",
                deleted, options.Value.RetentionDays);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Never let a failed purge stop the host: log it and try again on the next tick.
            logger.LogError(ex, "Refresh-token purge failed; will retry on the next tick.");
        }
    }
}
