using System.ComponentModel.DataAnnotations;

namespace WebApi.Models.Matches;

public class MatchControlRequest
{
    [Required]
    [MaxLength(20)]
    public string? Action { get; set; }

    [Required]
    [MaxLength(500)]
    public string? Reason { get; set; }
}
