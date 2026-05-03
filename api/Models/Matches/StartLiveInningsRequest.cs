using System.ComponentModel.DataAnnotations;

namespace WebApi.Models.Matches;

public class StartLiveInningsRequest
{
    [Required]
    public int? StrikerId { get; set; }

    [Required]
    public int? NonStrikerId { get; set; }
}
