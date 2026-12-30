namespace WebApi.Services;

using System.Data.Common;
using WebApi.Helpers;
using WebApi.Models.Analytics;
using WebApi.Models.Matches;
using WebApi.Repositories;

public interface IAnalyticsService
{
    Task<PlayerAnalyticsResponse> GetPlayerStats();
}

public class AnalyticsService : IAnalyticsService
{
    private const int StandardBallsPerOver = 6;

    private readonly IMatchRepository _matchRepository;
    private readonly ILiveScoringService _liveScoringService;
    private readonly IPlayerRepository _playerRepository;
    private readonly PlayerStatsCache _cache;
    private readonly ILogger<AnalyticsService> _logger;

    public AnalyticsService(
        IMatchRepository matchRepository,
        ILiveScoringService liveScoringService,
        IPlayerRepository playerRepository,
        PlayerStatsCache cache,
        ILogger<AnalyticsService> logger)
    {
        _matchRepository = matchRepository;
        _liveScoringService = liveScoringService;
        _playerRepository = playerRepository;
        _cache = cache;
        _logger = logger;
    }

    public Task<PlayerAnalyticsResponse> GetPlayerStats()
    {
        return _cache.GetOrBuild(_matchRepository.GetStatisticsVersion, BuildPlayerStats);
    }

    private async Task<PlayerAnalyticsResponse> BuildPlayerStats()
    {
        var allMatches = await _matchRepository.GetAll();
        // Matches ended early are also "Completed", and count: what players did before the end still stands.
        var completedMatches = allMatches.Where(m =>
            string.Equals(m.Status, MatchStatus.Completed, StringComparison.OrdinalIgnoreCase)).ToList();

        var allPlayers = (await _playerRepository.GetAll())
            .ToDictionary(p => p.PlayerId);

        var battingAccum = new Dictionary<int, BattingAccumulator>();
        var bowlingAccum = new Dictionary<int, BowlingAccumulator>();
        var unresolvedBattingKeys = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var unresolvedBowlingKeys = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var nextSyntheticPlayerId = -1;
        var skippedMatches = new List<SkippedMatch>();

        foreach (var match in completedMatches)
        {
            MatchSummaryResponse summary;
            try
            {
                summary = await _liveScoringService.GetSummary(match.MatchId);
            }
            // A database fault is not the match's: fail, so incomplete statistics are never kept.
            catch (Exception exception) when (exception is not DbException)
            {
                _logger.LogError(exception, "Match {MatchId} was left out of player statistics because it could not be read", match.MatchId);
                skippedMatches.Add(new SkippedMatch { MatchId = match.MatchId, Name = match.Name ?? string.Empty });
                continue;
            }

            var matchBatters = new HashSet<int>();
            var matchBowlers = new HashSet<int>();

            foreach (var innings in summary.Innings)
            {
                foreach (var batter in innings.BattingScorecard)
                {
                    var playerKey = ResolveAnalyticsPlayerKey(
                        batter.PlayerId,
                        batter.PlayerName,
                        innings.BattingTeamName,
                        unresolvedBattingKeys,
                        ref nextSyntheticPlayerId);
                    var accum = GetOrAdd(battingAccum, playerKey);
                    accum.PlayerName = batter.PlayerName;
                    accum.ClubName = allPlayers.TryGetValue(playerKey, out var p)
                        ? p.ClubName ?? string.Empty
                        : innings.BattingTeamName;

                    if (matchBatters.Add(playerKey))
                        accum.Matches++;

                    if (batter.Balls > 0 || batter.IsOut)
                    {
                        accum.Innings++;
                        if (!batter.IsOut) accum.NotOuts++;
                        accum.TotalRuns += batter.Runs;
                        accum.BallsFaced += batter.Balls;
                        accum.Fours += batter.Fours;
                        accum.Sixes += batter.Sixes;
                        if (batter.Runs > accum.HighScore) accum.HighScore = batter.Runs;
                        if (batter.Runs >= 100) accum.Hundreds++;
                        else if (batter.Runs >= 50) accum.Fifties++;
                    }
                }

                foreach (var bowler in innings.BowlingScorecard)
                {
                    var playerKey = ResolveAnalyticsPlayerKey(
                        bowler.PlayerId,
                        bowler.PlayerName,
                        innings.BowlingTeamName,
                        unresolvedBowlingKeys,
                        ref nextSyntheticPlayerId);
                    var accum = GetOrAdd(bowlingAccum, playerKey);
                    accum.PlayerName = bowler.PlayerName;
                    accum.ClubName = allPlayers.TryGetValue(playerKey, out var p)
                        ? p.ClubName ?? string.Empty
                        : innings.BowlingTeamName;

                    if (matchBowlers.Add(playerKey))
                        accum.Matches++;

                    var legalBalls = ParseLegalBalls(bowler.Overs, innings.BallsPerOver);
                    accum.LegalBalls += legalBalls;
                    if (legalBalls > 0)
                        accum.OverLengths.Add(innings.BallsPerOver);
                    accum.Maidens += bowler.Maidens;
                    accum.RunsConceded += bowler.RunsConceded;
                    accum.Wickets += bowler.Wickets;

                    if (bowler.Wickets > accum.BestWickets ||
                        (bowler.Wickets == accum.BestWickets && bowler.RunsConceded < accum.BestRuns))
                    {
                        accum.BestWickets = bowler.Wickets;
                        accum.BestRuns = bowler.RunsConceded;
                    }
                }
            }
        }

        var battingStats = battingAccum.Values
            .Where(a => a.Innings > 0)
            .Select(a =>
            {
                var dismissals = a.Innings - a.NotOuts;
                return new PlayerBattingStats
                {
                    PlayerId = a.PlayerId,
                    PlayerName = a.PlayerName,
                    ClubName = a.ClubName,
                    Matches = a.Matches,
                    Innings = a.Innings,
                    NotOuts = a.NotOuts,
                    TotalRuns = a.TotalRuns,
                    HighScore = a.HighScore,
                    Average = dismissals > 0 ? Math.Round((double)a.TotalRuns / dismissals, 2) : a.TotalRuns,
                    BallsFaced = a.BallsFaced,
                    StrikeRate = a.BallsFaced > 0 ? Math.Round((double)a.TotalRuns / a.BallsFaced * 100, 2) : 0,
                    Fifties = a.Fifties,
                    Hundreds = a.Hundreds,
                    Fours = a.Fours,
                    Sixes = a.Sixes
                };
            })
            .OrderByDescending(s => s.TotalRuns)
            .ThenByDescending(s => s.Average)
            .ToList();

        var bowlingStats = bowlingAccum.Values
            .Where(a => a.Wickets > 0 || a.LegalBalls > 0)
            .Select(a =>
            {
                // Overs of different lengths cannot be added together, so mixed figures use standard overs.
                var ballsPerOver = a.OverLengths.Count == 1 ? a.OverLengths.Single() : StandardBallsPerOver;
                var overs = $"{a.LegalBalls / ballsPerOver}.{a.LegalBalls % ballsPerOver}";
                var totalOversDecimal = a.LegalBalls / (double)ballsPerOver;
                return new PlayerBowlingStats
                {
                    PlayerId = a.PlayerId,
                    PlayerName = a.PlayerName,
                    ClubName = a.ClubName,
                    Matches = a.Matches,
                    Overs = overs,
                    Maidens = a.Maidens,
                    RunsConceded = a.RunsConceded,
                    Wickets = a.Wickets,
                    Average = a.Wickets > 0 ? Math.Round((double)a.RunsConceded / a.Wickets, 2) : 0,
                    Economy = totalOversDecimal > 0 ? Math.Round(a.RunsConceded / totalOversDecimal, 2) : 0,
                    BestBowling = a.BestWickets > 0 ? $"{a.BestWickets}/{a.BestRuns}" : "-"
                };
            })
            .OrderByDescending(s => s.Wickets)
            .ThenBy(s => s.Average)
            .ToList();

        return new PlayerAnalyticsResponse
        {
            Batting = battingStats,
            Bowling = bowlingStats,
            SkippedMatches = skippedMatches
        };
    }

    private static int ParseLegalBalls(string overs, int ballsPerOver)
    {
        if (string.IsNullOrWhiteSpace(overs)) return 0;
        var parts = overs.Split('.');
        if (!int.TryParse(parts[0], out var full)) return 0;
        var balls = full * ballsPerOver;
        if (parts.Length > 1 && int.TryParse(parts[1], out var rem))
            balls += rem;
        return balls;
    }

    private static int ResolveAnalyticsPlayerKey(
        int playerId,
        string? playerName,
        string? teamName,
        Dictionary<string, int> unresolvedPlayerKeys,
        ref int nextSyntheticPlayerId)
    {
        if (playerId > 0)
            return playerId;

        var unresolvedKey = $"{teamName ?? string.Empty}|{playerName ?? string.Empty}";
        if (!unresolvedPlayerKeys.TryGetValue(unresolvedKey, out var syntheticPlayerId))
        {
            syntheticPlayerId = nextSyntheticPlayerId--;
            unresolvedPlayerKeys[unresolvedKey] = syntheticPlayerId;
        }

        return syntheticPlayerId;
    }

    private static T GetOrAdd<T>(Dictionary<int, T> dict, int playerId) where T : new()
    {
        if (!dict.TryGetValue(playerId, out var val))
        {
            val = new T();
            if (val is BattingAccumulator ba) ba.PlayerId = playerId;
            if (val is BowlingAccumulator bwa) bwa.PlayerId = playerId;
            dict[playerId] = val;
        }
        return val;
    }

    private class BattingAccumulator
    {
        public int PlayerId { get; set; }
        public string PlayerName { get; set; } = string.Empty;
        public string ClubName { get; set; } = string.Empty;
        public int Matches { get; set; }
        public int Innings { get; set; }
        public int NotOuts { get; set; }
        public int TotalRuns { get; set; }
        public int HighScore { get; set; }
        public int BallsFaced { get; set; }
        public int Fours { get; set; }
        public int Sixes { get; set; }
        public int Fifties { get; set; }
        public int Hundreds { get; set; }
    }

    private class BowlingAccumulator
    {
        public int PlayerId { get; set; }
        public string PlayerName { get; set; } = string.Empty;
        public string ClubName { get; set; } = string.Empty;
        public int Matches { get; set; }
        public int LegalBalls { get; set; }
        public HashSet<int> OverLengths { get; } = new();
        public int Maidens { get; set; }
        public int RunsConceded { get; set; }
        public int Wickets { get; set; }
        public int BestWickets { get; set; }
        public int BestRuns { get; set; } = int.MaxValue;
    }
}
