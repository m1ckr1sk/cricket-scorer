namespace WebApi.Models.Auth;

using System.ComponentModel.DataAnnotations;

public class ChangePasswordRequest
{
    [Required]
    [MaxLength(128)]
    public string CurrentPassword { get; set; } = string.Empty;

    // BCrypt ignores anything after 72 bytes.
    [Required]
    [StringLength(72, MinimumLength = 12, ErrorMessage = "The new password must be 12 to 72 characters long.")]
    public string NewPassword { get; set; } = string.Empty;
}
