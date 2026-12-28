using System.ComponentModel.DataAnnotations;

namespace WebApi.Models.Matches;

public class MatchControlRequest
{
    [Required]
    [MaxLength(20)]
    public string? Action { get; set; }

    // Not needed to resume. When a match is ended, this is stored in the 200-character
    // result column after "Ended early: ".
    [MaxLength(180)]
    public string? Reason { get; set; }
}
