using System.ComponentModel.DataAnnotations;

namespace StockPilot.Api.Dtos;

public class CreateSupplierDto
{
    [Required(ErrorMessage = "The supplier name is required.")]
    [StringLength(100, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;
}