using Microsoft.EntityFrameworkCore;
using StockPilot.Api.Data;
using StockPilot.Api.Models;
using StockPilot.Api.Services.LowStock;

namespace StockPilot.Api.Tests;

public class LowStockScannerTests
{
    // xUnit creates a new instance of this class for every test, so every test gets its own database.
    private readonly string _dbName = Guid.NewGuid().ToString();
    private readonly int _productId;
    private readonly int _storeId;

    public LowStockScannerTests()
    {
        using var db = NewDb();
        var product = new Product { Name = "Coffee", Sku = "COF-1", UnitPrice = 5, Supplier = new Supplier { Name = "Acme" } };
        var store = new Store { Name = "Athens", Code = "ATH" };
        db.ProductStocks.Add(new ProductStock { Product = product, Store = store, Quantity = 20 });
        db.SaveChanges();
        _productId = product.Id;
        _storeId = store.Id;
    }

    private AppDbContext NewDb() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(_dbName).Options);

    private async Task SetStock(int quantity, int? reorderLevel)
    {
        using var db = NewDb();
        var stock = await db.ProductStocks.SingleAsync(s => s.ProductId == _productId && s.StoreId == _storeId);
        stock.Quantity = quantity;
        stock.ReorderLevel = reorderLevel;
        await db.SaveChangesAsync();
    }

    private async Task<LowStockScanResult> Scan()
    {
        using var db = NewDb();
        return await new LowStockScanner(db).ScanAsync();
    }

    private async Task<List<LowStockAlert>> Alerts()
    {
        using var db = NewDb();
        return await db.LowStockAlerts.AsNoTracking().OrderBy(a => a.Id).ToListAsync();
    }

    [Fact]
    public async Task Opens_an_alert_when_quantity_is_at_or_below_the_level()
    {
        await SetStock(5, 5); // exactly at the level counts as low

        var result = await Scan();

        Assert.Equal(new LowStockScanResult(1, 0), result);
        var alert = Assert.Single(await Alerts());
        Assert.Equal(_productId, alert.ProductId);
        Assert.Equal(_storeId, alert.StoreId);
        Assert.Equal(5, alert.QuantityAtDetection);
        Assert.Equal(5, alert.ReorderLevelAtDetection);
        Assert.Null(alert.ResolvedAt);
    }

    [Fact]
    public async Task No_alert_when_quantity_is_above_the_level()
    {
        await SetStock(6, 5);

        var result = await Scan();

        Assert.Equal(new LowStockScanResult(0, 0), result);
        Assert.Empty(await Alerts());
    }

    [Fact]
    public async Task No_alert_when_no_level_is_set()
    {
        await SetStock(0, null);

        await Scan();

        Assert.Empty(await Alerts());
    }

    [Fact]
    public async Task Scanning_twice_does_not_duplicate_the_alert()
    {
        await SetStock(3, 5);
        await Scan();

        var second = await Scan();

        Assert.Equal(new LowStockScanResult(0, 0), second);
        Assert.Single(await Alerts());
    }

    [Fact]
    public async Task Resolves_the_alert_when_stock_is_back_above_the_level()
    {
        await SetStock(3, 5);
        await Scan();
        await SetStock(20, 5);

        var result = await Scan();

        Assert.Equal(new LowStockScanResult(0, 1), result);
        Assert.NotNull(Assert.Single(await Alerts()).ResolvedAt);
    }

    [Fact]
    public async Task Resolves_the_alert_when_the_level_is_removed()
    {
        await SetStock(3, 5);
        await Scan();
        await SetStock(3, null);

        var result = await Scan();

        Assert.Equal(new LowStockScanResult(0, 1), result);
        Assert.NotNull(Assert.Single(await Alerts()).ResolvedAt);
    }

    [Fact]
    public async Task Opens_a_new_alert_when_stock_drops_again_and_keeps_the_history()
    {
        await SetStock(3, 5);
        await Scan();
        await SetStock(20, 5);
        await Scan();
        await SetStock(2, 5);

        var result = await Scan();

        Assert.Equal(new LowStockScanResult(1, 0), result);
        var alerts = await Alerts();
        Assert.Equal(2, alerts.Count);
        Assert.NotNull(alerts[0].ResolvedAt);
        Assert.Null(alerts[1].ResolvedAt);
        Assert.Equal(2, alerts[1].QuantityAtDetection);
    }
}