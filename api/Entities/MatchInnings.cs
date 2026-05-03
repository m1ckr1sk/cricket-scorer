namespace WebApi.Entities;

public class MatchInnings
{
    public int InningsId { get; set; }
    public int MatchId { get; set; }
    public int InningsNumber { get; set; }
    public int BattingTeamId { get; set; }
    public int BowlingTeamId { get; set; }
    public int Runs { get; set; }
    public int Wickets { get; set; }
    public decimal Overs { get; set; }
    public int Extras { get; set; }
    public int? OpeningStrikerPlayerId { get; set; }
    public int? OpeningNonStrikerPlayerId { get; set; }
    public int? StrikerPlayerId { get; set; }
    public int? NonStrikerPlayerId { get; set; }
    public string? BattingOrderJson { get; set; }
    public bool IsComplete { get; set; }
}
