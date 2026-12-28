using System.ComponentModel.DataAnnotations;

namespace WebApi.Models.Matches;

public class RecordDeliveryRequest
{
    [Required]
    [MaxLength(100)]
    public string? EventType { get; set; }

    public int? Runs { get; set; }

    public int? BowlerId { get; set; }

    public int? NextBatterId { get; set; }

    [MaxLength(100)]
    public string? DismissalType { get; set; }

    public int? FielderId { get; set; }
    public int? SecondFielderId { get; set; }

    [MaxLength(20)]
    public string? NoBallAdditionalType { get; set; }

    /// <summary>Chosen by the client. Sending the same delivery again with the same ID records it only once.</summary>
    public Guid? RequestId { get; set; }
}
