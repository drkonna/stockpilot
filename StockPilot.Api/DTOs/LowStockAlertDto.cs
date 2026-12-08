namespace StockPilot.Api.Dtos;

public class LowStockAlertDto
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public int StoreId { get; set; }
    public string StoreName { get; set; } = string.Empty;
    public string StoreCode { get; set; } = string.Empty;
    public int QuantityAtDetection { get; set; }
    public int ReorderLevelAtDetection { get; set; }
    public DateTime CreatedAt { get; set; }
}