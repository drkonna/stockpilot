using Microsoft.Extensions.Options;
using StockPilot.Api.Services.Email;

namespace StockPilot.Api.Services.LowStock;

// Thin on purpose: it only decides WHEN to scan. WHAT a scan does lives in LowStockScanner (and is tested there).
public class LowStockMonitor(
    IServiceScopeFactory scopeFactory,
    IOptions<LowStockOptions> options,
    IOptions<EmailOptions> emailOptions,
    ILogger<LowStockMonitor> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromSeconds(options.Value.ScanIntervalSeconds);
        using var timer = new PeriodicTimer(interval);
        logger.LogInformation("Low-stock monitor started; scanning every {Seconds} s.", interval.TotalSeconds);

        // Logged once, at startup: a reminder every 5 minutes would only bury the other logs.
        if (!emailOptions.Value.IsEnabled)
        {
            logger.LogWarning(
                "Low-stock email notifications are DISABLED: Email:Provider is {Provider} but Email:ApiKey is empty. " +
                "Alerts are still tracked and will be emailed after the key is set and the app restarts.",
                emailOptions.Value.Provider);
        }

        try
        {
            // Scan once right away, then once per tick, until the app shuts down.
            do
            {
                await ScanOnceAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown: stoppingToken was cancelled.
        }

        logger.LogInformation("Low-stock monitor stopped.");
    }

    private async Task ScanOnceAsync(CancellationToken ct)
    {
        try
        {
            // The monitor is a singleton, but the scanner and AppDbContext are scoped:
            // so every scan gets its own scope, like a tiny "HTTP request" created by hand.
            await using var scope = scopeFactory.CreateAsyncScope();
            var scanner = scope.ServiceProvider.GetRequiredService<LowStockScanner>();
            var result = await scanner.ScanAsync(ct);

            if (result.Opened > 0 || result.Resolved > 0)
            {
                logger.LogInformation("Low-stock scan: {Opened} alert(s) opened, {Resolved} resolved.",
                    result.Opened, result.Resolved);
            }

            // Runs on every tick, not only when alerts opened: that is how a failed email gets retried.
            var notifier = scope.ServiceProvider.GetRequiredService<LowStockNotifier>();
            var notified = await notifier.NotifyAsync(ct);

            if (notified.EmailsSent > 0 || notified.EmailsFailed > 0)
            {
                logger.LogInformation("Low-stock emails: {Sent} sent, {Failed} failed, {Alerts} alert(s) marked as notified.",
                    notified.EmailsSent, notified.EmailsFailed, notified.AlertsNotified);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // An unhandled exception here would stop the whole host. Log it and try again on the next tick.
            logger.LogError(ex, "Low-stock scan failed; will retry on the next tick.");
        }
    }
}