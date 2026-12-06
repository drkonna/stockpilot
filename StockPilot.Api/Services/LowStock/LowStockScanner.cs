using Microsoft.EntityFrameworkCore;
using StockPilot.Api.Data;
using StockPilot.Api.Models;

namespace StockPilot.Api.Services.LowStock;

public record LowStockScanResult(int Opened, int Resolved);

// Compares "what is low right now" with "which alerts are open" and brings the alerts in line.
// It has no timer on purpose: the background service decides WHEN to scan, this class decides WHAT changes.
public class LowStockScanner(AppDbContext db)
{
    public async Task<LowStockScanResult> ScanAsync(CancellationToken ct = default)
    {
        var lowNow = await db.ProductStocks
            .AsNoTracking()
            .Where(ps => ps.ReorderLevel != null && ps.Quantity <= ps.ReorderLevel)
            .Select(ps => new { ps.ProductId, ps.StoreId, ps.Quantity, ReorderLevel = ps.ReorderLevel!.Value })
            .ToListAsync(ct);

        var openAlerts = await db.LowStockAlerts
            .Where(a => a.ResolvedAt == null)
            .ToListAsync(ct);

        var openKeys = openAlerts.Select(a => (a.ProductId, a.StoreId)).ToHashSet();
        var lowKeys = lowNow.Select(x => (x.ProductId, x.StoreId)).ToHashSet();

        var toOpen = lowNow.Where(x => !openKeys.Contains((x.ProductId, x.StoreId))).ToList();
        foreach (var x in toOpen)
        {
            db.LowStockAlerts.Add(new LowStockAlert
            {
                ProductId = x.ProductId,
                StoreId = x.StoreId,
                QuantityAtDetection = x.Quantity,
                ReorderLevelAtDetection = x.ReorderLevel
            });
        }

        var now = DateTime.UtcNow;
        var toResolve = openAlerts.Where(a => !lowKeys.Contains((a.ProductId, a.StoreId))).ToList();
        foreach (var a in toResolve)
        {
            a.ResolvedAt = now;
        }

        if (toOpen.Count > 0 || toResolve.Count > 0)
        {
            await db.SaveChangesAsync(ct);
        }

        return new LowStockScanResult(toOpen.Count, toResolve.Count);
    }
}