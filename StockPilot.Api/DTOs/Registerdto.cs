using System.ComponentModel.DataAnnotations;
 
namespace StockPilot.Api.Dtos;
 
public class RegisterDto
{
    [Required(ErrorMessage = "The email is required.")]
    [EmailAddress(ErrorMessage = "Invalid email address.")]
    public string Email { get; set; } = string.Empty;
 
    [Required(ErrorMessage = "The password is required.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "The password must have at least 8 characters.")]
    public string Password { get; set; } = string.Empty;
}