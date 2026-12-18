using System.ComponentModel.DataAnnotations;

namespace StockPilot.Api.Dtos;

public class UpdateStoreDto
{
    [Required(ErrorMessage = "The store name is required.")]
    [StringLength(100, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "The store code is required.")]
    [StringLength(20, MinimumLength = 2)]
    public string Code { get; set; } = string.Empty;
}