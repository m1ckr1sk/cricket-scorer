namespace WebApi.Models.Auth;

using System.ComponentModel.DataAnnotations;

public class LoginRequest
{
    [Required]
    [MaxLength(128)]
    public string Username { get; set; } = string.Empty;

    [Required]
    [MaxLength(128)]
    public string Password { get; set; } = string.Empty;
}
