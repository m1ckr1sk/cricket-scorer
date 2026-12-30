using WebApi.Entities;

namespace WebApi.Models.Matches;

public class MatchSummaryResponse
{
    public Match Match { get; set; } = new();
    public string HomeTeamName { get; set; } = string.Empty;
    public string AwayTeamName { get; set; } = string.Empty;
    public List<InningsScorecardSummary> Innings { get; set; } = new();
    public MatchKeyPerformers KeyPerformers { get; set; } = new();
}

public class InningsScorecardSummary
{
    public int InningsId { get; set; }
    public int InningsNumber { get; set; }
    public string BattingTeamName { get; set; } = string.Empty;
    public string BowlingTeamName { get; set; } = string.Empty;
    public int Runs { get; set; }
    public int Wickets { get; set; }
    public string Overs { get; set; } = "0.0";
    public int BallsPerOver { get; set; } = 6;
    public int Extras { get; set; }
    public bool IsComplete { get; set; }
    public List<LiveBatterState> BattingScorecard { get; set; } = new();
    public List<LiveBowlerState> BowlingScorecard { get; set; } = new();
    public List<LiveFallOfWicket> FallOfWickets { get; set; } = new();
}

public class MatchKeyPerformers
{
    public LiveBatterState? TopScorer { get; set; }
    public LiveBowlerState? BestBowling { get; set; }

    public static MatchKeyPerformers From(IEnumerable<InningsScorecardSummary> inningsSummaries)
    {
        var allBatters = inningsSummaries.SelectMany(innings => innings.BattingScorecard).ToList();
        var allBowlers = inningsSummaries.SelectMany(innings => innings.BowlingScorecard).ToList();

        var topScorer = allBatters
            .OrderByDescending(batter => batter.Runs)
            .FirstOrDefault();

        var bestBowling = allBowlers
            .Where(bowler => bowler.Wickets > 0)
            .OrderByDescending(bowler => bowler.Wickets)
            .ThenBy(bowler => bowler.RunsConceded)
            .FirstOrDefault();

        return new MatchKeyPerformers
        {
            TopScorer = topScorer,
            BestBowling = bestBowling
        };
    }
}
