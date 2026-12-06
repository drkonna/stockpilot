using System.ComponentModel.DataAnnotations;

namespace StockPilot.Api.Services.LowStock;

public class LowStockOptions
{
    public const string SectionName = "LowStock";

    public bool Enabled { get; init; } = true;

    [Range(1, 86_400)]
    public int ScanIntervalSeconds { get; init; } = 300;
}