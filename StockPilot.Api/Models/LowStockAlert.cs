namespace StockPilot.Api.Models;

// An alert is opened when a store's stock of a product falls to or below its reorder level,
// and resolved when it recovers. While it is open, no second alert is created for the same pair.
public class LowStockAlert
{
    public int Id { get; set; }

    public int ProductId { get; set; }
    public Product? Product { get; set; }

    public int StoreId { get; set; }
    public Store? Store { get; set; }

    // Snapshot taken at detection time: the live values may change afterwards.
    public int QuantityAtDetection { get; set; }
    public int ReorderLevelAtDetection { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // null = the alert is still open
    public DateTime? ResolvedAt { get; set; }

    // null = no email about this alert has gone out yet; the next scan will try again.
    public DateTime? NotifiedAt { get; set; }
}