using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StockPilot.Api.Data;
using StockPilot.Api.Models;
using StockPilot.Api.Services.Email;
using StockPilot.Api.Services.LowStock;

namespace StockPilot.Api.Tests;

public class LowStockMonitorTests
{
    [Fact]
    public async Task Monitor_scans_right_after_start_and_stops_cleanly()
    {
        var dbName = Guid.NewGuid().ToString();
        var services = new ServiceCollection();
        services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(dbName));
        services.AddScoped<LowStockScanner>();
        services.AddScoped<LowStockNotifier>();
        services.AddSingleton<IEmailSender, LogEmailSender>();
        services.AddLogging();
        services.AddOptions<EmailOptions>();
        await using var provider = services.BuildServiceProvider();

        using (var scope = provider.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.ProductStocks.Add(new ProductStock
            {
                Product = new Product { Name = "Coffee", Sku = "COF-1", UnitPrice = 5, Supplier = new Supplier { Name = "Acme" } },
                Store = new Store { Name = "Athens", Code = "ATH" },
                Quantity = 1,
                ReorderLevel = 5
            });
            await db.SaveChangesAsync();
        }

        // A one-hour interval: if an alert appears, it came from the scan that runs immediately at start.
        var monitor = new LowStockMonitor(
            provider.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new LowStockOptions { ScanIntervalSeconds = 3600 }),
            Options.Create(new EmailOptions()),
            NullLogger<LowStockMonitor>.Instance);

        await monitor.StartAsync(CancellationToken.None);
        try
        {
            var found = false;
            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (!found && DateTime.UtcNow < deadline)
            {
                using var scope = provider.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                found = await db.LowStockAlerts.AnyAsync();
                if (!found) await Task.Delay(50);
            }
            Assert.True(found, "The monitor did not open an alert within 5 seconds.");
        }
        finally
        {
            // Must return quickly: cancelling the token has to wake the monitor up from its long wait.
            await monitor.StopAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5));
        }
    }
}