using System.ComponentModel.DataAnnotations;

namespace WebApi.Models.Matches;

public class MatchControlRequest
{
    [Required]
    [MaxLength(20)]
    public string? Action { get; set; }

    [Required]
    // Stored in the 200-character result column, after a prefix such as "Ended early: ".
    [MaxLength(180)]
    public string? Reason { get; set; }
}
