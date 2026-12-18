using System.ComponentModel.DataAnnotations;

namespace StockPilot.Api.Dtos;

public class CreateProductDto
{
    [Required(ErrorMessage = "The name is required.")]
    [StringLength(200, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "The SKU is required.")]
    [StringLength(50)]
    public string Sku { get; set; } = string.Empty;

    [Range(0, int.MaxValue, ErrorMessage = "The quantity cannot be negative.")]
    public int QuantityInStock { get; set; }

    [Range(0.01, double.MaxValue, ErrorMessage = "The price must be a positive number.")]
    public decimal UnitPrice { get; set; }

    //[Range(1, int.MaxValue, ErrorMessage = "Select a valid category.")]
    public int? CategoryId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Select a valid supplier.")]
    public int SupplierId { get; set; }

    public int? ProductFamilyId { get; set; }

    [StringLength(50)]
    public string? Color { get; set; }

    [StringLength(50)]
    public string? Size { get; set; }
}