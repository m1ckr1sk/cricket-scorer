using System.ComponentModel.DataAnnotations;

namespace WebApi.Models.Matches;

public class UpdateStrikerRequest
{
    [Required]
    public int? StrikerId { get; set; }
}
