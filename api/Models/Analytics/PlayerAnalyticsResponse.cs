namespace WebApi.Models.Analytics;

public class PlayerAnalyticsResponse
{
    public List<PlayerBattingStats> Batting { get; set; } = new();
    public List<PlayerBowlingStats> Bowling { get; set; } = new();
    public List<SkippedMatch> SkippedMatches { get; set; } = new();
}

public class SkippedMatch
{
    public int MatchId { get; set; }
    public string Name { get; set; } = string.Empty;
}

public class PlayerBattingStats
{
    public int PlayerId { get; set; }
    public string PlayerName { get; set; } = string.Empty;
    public string ClubName { get; set; } = string.Empty;
    public int Matches { get; set; }
    public int Innings { get; set; }
    public int NotOuts { get; set; }
    public int TotalRuns { get; set; }
    public int HighScore { get; set; }
    public double Average { get; set; }
    public int BallsFaced { get; set; }
    public double StrikeRate { get; set; }
    public int Fifties { get; set; }
    public int Hundreds { get; set; }
    public int Fours { get; set; }
    public int Sixes { get; set; }
}

public class PlayerBowlingStats
{
    public int PlayerId { get; set; }
    public string PlayerName { get; set; } = string.Empty;
    public string ClubName { get; set; } = string.Empty;
    public int Matches { get; set; }
    public string Overs { get; set; } = "0.0";
    public int Maidens { get; set; }
    public int RunsConceded { get; set; }
    public int Wickets { get; set; }
    public double Average { get; set; }
    public double Economy { get; set; }
    public string BestBowling { get; set; } = string.Empty;
}
