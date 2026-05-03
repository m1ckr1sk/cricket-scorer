using System.ComponentModel.DataAnnotations;

namespace WebApi.Models.Matches;

public class RecordDeliveryRequest
{
    [Required]
    public string? EventType { get; set; }

    public int? Runs { get; set; }

    public int? BowlerId { get; set; }

    public int? NextBatterId { get; set; }

    public string? DismissalType { get; set; }
}
