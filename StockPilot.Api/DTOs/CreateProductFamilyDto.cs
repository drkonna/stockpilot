using System.ComponentModel.DataAnnotations;

namespace StockPilot.Api.Dtos;

public class CreateProductFamilyDto
{
    [Required(ErrorMessage = "The product family name is required.")]
    [StringLength(100, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;
}