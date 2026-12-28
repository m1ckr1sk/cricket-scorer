namespace WebApi.Models.Matches;

/// <summary>What the client expects to undo, so a repeated request does not undo something else as well.</summary>
public class UndoRequest
{
    /// <summary>The delivery to remove, from <see cref="LiveScoreResponse.LastDeliveryId"/>.</summary>
    public int? DeliveryId { get; set; }

    /// <summary>Reopen a match that was ended early.</summary>
    public bool Reopen { get; set; }
}
