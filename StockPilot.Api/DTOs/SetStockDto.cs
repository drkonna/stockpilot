using System.ComponentModel.DataAnnotations;

namespace StockPilot.Api.Dtos;

public class SetStockDto
{
    [Required(ErrorMessage = "The quantity is required.")]
    [Range(0, int.MaxValue, ErrorMessage = "The quantity cannot be negative.")]
    public int? Quantity { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "The reorder level cannot be negative.")]
    public int? ReorderLevel { get; set; }
}