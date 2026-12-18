using System.ComponentModel.DataAnnotations;
 
namespace StockPilot.Api.Dtos;
 
public class LoginDto
{
    [Required(ErrorMessage = "The email is required.")]
    [EmailAddress(ErrorMessage = "Invalid email address.")]
    public string Email { get; set; } = string.Empty;
 
    [Required(ErrorMessage = "The password is required.")]
    public string Password { get; set; } = string.Empty;
}
 