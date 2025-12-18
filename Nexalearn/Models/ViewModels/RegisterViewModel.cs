using System.ComponentModel.DataAnnotations;

namespace Nexalearn.Models.ViewModels;

public class RegisterViewModel
{
    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [MaxLength(150)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [DataType(DataType.Password)]
    [MinLength(8, ErrorMessage = "Password must be at least 8 characters.")]
    [RegularExpression(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[!@#$%^&*()_+\-={}\[\]:;'""<>?,./]).{8,}$", ErrorMessage = "Password must include upper, lower, number and symbol.")]
    public string Password { get; set; } = string.Empty;

    [Required]
    [DataType(DataType.Password)]
    [Compare("Password", ErrorMessage = "Passwords do not match.")]
    public string ConfirmPassword { get; set; } = string.Empty;

    [Required]
    [MaxLength(200)]
    [MinLength(5)]
    public string Address { get; set; } = string.Empty;

    [Required]
    [MaxLength(20)]
    [RegularExpression("^[A-Za-z0-9 -]{4,20}$", ErrorMessage = "Invalid postal code format.")]
    public string PostalCode { get; set; } = string.Empty;
}

