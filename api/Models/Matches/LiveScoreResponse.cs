using WebApi.Entities;

namespace WebApi.Models.Matches;

public class LiveScoreResponse
{
    public Match Match { get; set; } = new();
    public string HomeTeamName { get; set; } = string.Empty;
    public string AwayTeamName { get; set; } = string.Empty;
    public bool CanStartInnings { get; set; }
    public bool CanStartNextInnings { get; set; }
    public bool CanUndo { get; set; }
    /// <summary>The match was ended before play finished. Undo then reopens it and removes no delivery.</summary>
    public bool EndedEarly { get; set; }
    /// <summary>The delivery that undo would remove.</summary>
    public int? LastDeliveryId { get; set; }
    public int? TargetRuns { get; set; }
    public LiveInningsState? CurrentInnings { get; set; }
    public List<LiveInningsSummary> Innings { get; set; } = new();
    public List<LivePlayerOption> AvailableBatters { get; set; } = new();
    public List<LivePlayerOption> AvailableBowlers { get; set; } = new();
}

public class LiveInningsSummary
{
    public int InningsId { get; set; }
    public int InningsNumber { get; set; }
    public string BattingTeamName { get; set; } = string.Empty;
    public string BowlingTeamName { get; set; } = string.Empty;
    public int Runs { get; set; }
    public int Wickets { get; set; }
    public string Overs { get; set; } = "0.0";
    public int Extras { get; set; }
    public bool IsComplete { get; set; }
}

public class LiveInningsState : LiveInningsSummary
{
    /// <summary>How many more wickets the side could lose before being all out.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public int WicketsInHand { get; set; }

    public double CurrentRunRate { get; set; }
    public double? RequiredRunRate { get; set; }
    public bool RequiresBowlerSelection { get; set; }
    public int LegalBallsInCurrentOver { get; set; }
    public LiveBatterState? Striker { get; set; }
    public LiveBatterState? NonStriker { get; set; }
    public LiveBowlerState? CurrentBowler { get; set; }

    /// <summary>Who bowled the over just finished, and so cannot bowl the next one. Only set between overs.</summary>
    public int? PreviousBowlerId { get; set; }

    public LivePartnership? CurrentPartnership { get; set; }
    public List<LiveBatterState> BattingScorecard { get; set; } = new();
    public List<LiveBowlerState> BowlingScorecard { get; set; } = new();
    public List<LiveFallOfWicket> FallOfWickets { get; set; } = new();
    public List<string> RecentDeliveries { get; set; } = new();
}

public class LivePlayerOption
{
    public int PlayerId { get; set; }
    public string PlayerName { get; set; } = string.Empty;
}

public class LiveBatterState : LivePlayerOption
{
    public int Runs { get; set; }
    public int Balls { get; set; }
    public int Fours { get; set; }
    public int Sixes { get; set; }
    public double StrikeRate { get; set; }
    public bool IsOnStrike { get; set; }
    /// <summary>They have come in to bat, whether or not they have faced a ball.</summary>
    public bool HasBatted { get; set; }
    public bool IsOut { get; set; }
    public string? Dismissal { get; set; }
}

public class LiveBowlerState : LivePlayerOption
{
    public string Overs { get; set; } = "0.0";
    public int Maidens { get; set; }
    public int RunsConceded { get; set; }
    public int Wickets { get; set; }
    public double Economy { get; set; }
    public bool IsCurrent { get; set; }
}

public class LivePartnership
{
    public string Batters { get; set; } = string.Empty;
    public int Runs { get; set; }
    public int Balls { get; set; }
}

public class LiveFallOfWicket
{
    public int WicketNumber { get; set; }
    public int Score { get; set; }
    public string PlayerName { get; set; } = string.Empty;
    public string Over { get; set; } = "0.0";
}
