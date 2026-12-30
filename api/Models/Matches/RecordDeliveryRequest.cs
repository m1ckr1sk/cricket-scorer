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

    /// <summary>The batter who is out or retires. The striker, if left out.</summary>
    public int? DismissedBatterId { get; set; }

    /// <summary>Who faces the next ball, for when the runs do not settle it, as after a run out.</summary>
    public int? NextStrikerId { get; set; }

    public int? FielderId { get; set; }
    public int? SecondFielderId { get; set; }

    [MaxLength(20)]
    public string? NoBallAdditionalType { get; set; }

    /// <summary>
    /// The last delivery the client knew of, or 0 for none in this innings. If there has been another
    /// since, or it was undone, this one is refused.
    /// </summary>
    public int? AfterDeliveryId { get; set; }

    /// <summary>Chosen by the client. Sending the same delivery again with the same ID records it only once.</summary>
    public Guid? RequestId { get; set; }
}
