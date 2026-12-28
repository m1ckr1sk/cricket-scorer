namespace WebApi.Entities;

public class BallDelivery
{
    public int BallId { get; set; }
    public int InningsId { get; set; }
    public int OverNumber { get; set; }
    public int BallNumber { get; set; }
    public int BatsmanId { get; set; }
    public int BowlerId { get; set; }
    public int RunsScored { get; set; }
    public string? Extras { get; set; }
    public int ExtraRuns { get; set; }
    public bool IsLegalDelivery { get; set; }
    public string? DismissalType { get; set; }
    public int? DismissedBatsmanId { get; set; }
    public int? IncomingBatterId { get; set; }
    public int? FielderId { get; set; }
    public int? SecondFielderId { get; set; }
    public string? OtherDetails { get; set; }
    public Guid? RequestId { get; set; }
}
