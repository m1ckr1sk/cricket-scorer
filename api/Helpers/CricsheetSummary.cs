using System.Text.Json;
using WebApi.Entities;
using WebApi.Models.Matches;

namespace WebApi.Helpers;

/// <summary>Works out the scorecards of an imported match from its Cricsheet document.</summary>
internal static class CricsheetSummary
{
    /// <summary>The summary, or null if the document has no match information.</summary>
    public static MatchSummaryResponse? Build(
        Match match,
        IEnumerable<MatchTeamSelection> selections,
        IReadOnlyDictionary<int, Team> teamsById,
        IReadOnlyDictionary<int, Player> playersById)
    {
        var document = JsonSerializer.Deserialize<CricsheetMatchDocument>(match.CricsheetJson!);
        if (document?.Info == null)
            return null;

        var teamPlayerIds = BuildCricsheetTeamPlayerIds(selections, teamsById, playersById);
        var fallbackPlayerIds = BuildFallbackCricsheetPlayerIds(document);
        var inningsSummaries = document.Innings
            .Select((innings, index) => BuildCricsheetInningsSummary(document, innings, index + 1, teamPlayerIds, fallbackPlayerIds))
            .ToList();

        return new MatchSummaryResponse
        {
            Match = match,
            HomeTeamName = document.Info.Teams.ElementAtOrDefault(0) ?? string.Empty,
            AwayTeamName = document.Info.Teams.ElementAtOrDefault(1) ?? string.Empty,
            Innings = inningsSummaries,
            KeyPerformers = MatchKeyPerformers.From(inningsSummaries)
        };
    }

    private static Dictionary<string, Dictionary<string, int>> BuildCricsheetTeamPlayerIds(
        IEnumerable<MatchTeamSelection> selections,
        IReadOnlyDictionary<int, Team> teamsById,
        IReadOnlyDictionary<int, Player> playersById)
    {
        var map = new Dictionary<string, Dictionary<string, int>>(StringComparer.OrdinalIgnoreCase);
        foreach (var selection in selections)
        {
            if (!teamsById.TryGetValue(selection.TeamId, out var team))
                continue;
            if (!playersById.TryGetValue(selection.PlayerId, out var player))
                continue;
            if (string.IsNullOrWhiteSpace(team.Name) || string.IsNullOrWhiteSpace(player.Name))
                continue;

            if (!map.TryGetValue(team.Name, out var teamPlayers))
            {
                teamPlayers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                map[team.Name] = teamPlayers;
            }

            teamPlayers[player.Name] = selection.PlayerId;
        }

        return map;
    }

    private static Dictionary<string, int> BuildFallbackCricsheetPlayerIds(CricsheetMatchDocument document)
    {
        var ids = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var person in document.Info?.Registry?.People ?? new Dictionary<string, string>())
        {
            if (!string.IsNullOrWhiteSpace(person.Key) && TryParseInternalCricsheetPlayerId(person.Value, out var playerId))
                ids[person.Key] = playerId;
        }

        return ids;
    }

    private static bool TryParseInternalCricsheetPlayerId(string? value, out int playerId)
    {
        playerId = 0;
        if (string.IsNullOrWhiteSpace(value))
            return false;

        if (int.TryParse(value, out playerId) && playerId > 0)
            return true;

        const string prefix = "00000000-0000-0000-0000-";
        if (value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            && int.TryParse(value[prefix.Length..], out playerId)
            && playerId > 0)
        {
            return true;
        }

        return false;
    }

    private static InningsScorecardSummary BuildCricsheetInningsSummary(
        CricsheetMatchDocument document,
        CricsheetInnings innings,
        int inningsNumber,
        IReadOnlyDictionary<string, Dictionary<string, int>> teamPlayerIds,
        IReadOnlyDictionary<string, int> fallbackPlayerIds)
    {
        var battingTeamName = innings.Team ?? string.Empty;
        var bowlingTeamName = document.Info?.Teams.FirstOrDefault(team => !string.Equals(team, battingTeamName, StringComparison.Ordinal)) ?? string.Empty;
        var battingOrder = document.Info?.Players.TryGetValue(battingTeamName, out var listedPlayers) == true
            ? listedPlayers
            : [];

        var ballsPerOver = document.Info?.BallsPerOver is > 0 and var length ? length : 6;

        var batterStats = new Dictionary<string, CricsheetBatterAccumulator>(StringComparer.Ordinal);
        var bowlerStats = new Dictionary<string, CricsheetBowlerAccumulator>(StringComparer.Ordinal);
        var fallOfWickets = new List<LiveFallOfWicket>();

        for (var index = 0; index < battingOrder.Count; index++)
            batterStats[battingOrder[index]] = new CricsheetBatterAccumulator(battingOrder[index], index);

        var totalRuns = (innings.PenaltyRuns?.Pre ?? 0) + (innings.PenaltyRuns?.Post ?? 0);
        var totalExtras = totalRuns;
        var wickets = 0;
        var legalBalls = 0;
        var battingSequence = battingOrder.Count;
        var battedCount = 0;

        // Imported matches only show who batted by who was at the crease, so this misses
        // anyone who came in after the last ball.
        void NoteAtCrease(CricsheetBatterAccumulator batter) => batter.BattedPosition ??= battedCount++;

        foreach (var over in innings.Overs.OrderBy(entry => entry.OverNumber ?? int.MaxValue))
        {
            foreach (var delivery in over.Deliveries)
            {
                var batterName = delivery.Batter ?? "Unknown batter";
                if (!batterStats.TryGetValue(batterName, out var batter))
                {
                    batter = new CricsheetBatterAccumulator(batterName, battingSequence++);
                    batterStats[batterName] = batter;
                }

                NoteAtCrease(batter);
                ResumeIfRetiredHurt(batter);
                if (delivery.NonStriker != null && batterStats.TryGetValue(delivery.NonStriker, out var nonStriker))
                {
                    NoteAtCrease(nonStriker);
                    ResumeIfRetiredHurt(nonStriker);
                }

                var batterRuns = delivery.Runs?.Batter ?? 0;
                var extraRuns = delivery.Runs?.Extras ?? 0;
                var deliveryTotal = delivery.Runs?.Total ?? batterRuns + extraRuns;
                var isLegalDelivery = !IsCricsheetIllegalDelivery(delivery);

                batter.Runs += batterRuns;
                if (isLegalDelivery || (delivery.Extras?.NoBalls ?? 0) > 0)
                    batter.Balls += 1;
                if (batterRuns == 4 && delivery.Runs?.NonBoundary != true)
                    batter.Fours += 1;
                if (batterRuns == 6 && delivery.Runs?.NonBoundary != true)
                    batter.Sixes += 1;

                if (!string.IsNullOrWhiteSpace(delivery.Bowler))
                {
                    var bowlerName = delivery.Bowler!;
                    if (!bowlerStats.TryGetValue(bowlerName, out var bowler))
                    {
                        bowler = new CricsheetBowlerAccumulator(bowlerName);
                        bowlerStats[bowlerName] = bowler;
                    }

                    if (isLegalDelivery)
                        bowler.LegalBalls += 1;

                    var bowlerConcededRuns = batterRuns + (delivery.Extras?.Wides ?? 0) + (delivery.Extras?.NoBalls ?? 0);
                    bowler.RunsConceded += bowlerConcededRuns;
                    bowler.CurrentOverRuns += bowlerConcededRuns;

                    if (isLegalDelivery && bowler.LegalBalls % ballsPerOver == 0)
                    {
                        if (bowler.CurrentOverRuns == 0)
                            bowler.Maidens += 1;

                        bowler.CurrentOverRuns = 0;
                    }
                }

                totalRuns += deliveryTotal;
                totalExtras += extraRuns;
                if (isLegalDelivery)
                    legalBalls += 1;

                foreach (var wicket in delivery.Wickets)
                {
                    if (string.IsNullOrWhiteSpace(wicket.PlayerOut))
                        continue;

                    if (!batterStats.TryGetValue(wicket.PlayerOut, out var outBatter))
                    {
                        outBatter = new CricsheetBatterAccumulator(wicket.PlayerOut, battingSequence++);
                        batterStats[wicket.PlayerOut] = outBatter;
                    }

                    NoteAtCrease(outBatter);
                    outBatter.Dismissal = BuildCricsheetDismissal(wicket, delivery.Bowler);
                    if (Dismissals.IsRetiredNotOut(wicket.Kind))
                        continue;

                    outBatter.IsOut = true;
                    wickets += 1;

                    fallOfWickets.Add(new LiveFallOfWicket
                    {
                        WicketNumber = wickets,
                        Score = totalRuns,
                        PlayerName = wicket.PlayerOut,
                        Over = FormatCricsheetOver(over.OverNumber, delivery, legalBalls, ballsPerOver)
                    });

                    if (!string.IsNullOrWhiteSpace(delivery.Bowler)
                        && Dismissals.CreditsBowler(wicket.Kind)
                        && bowlerStats.TryGetValue(delivery.Bowler, out var wicketBowler))
                    {
                        wicketBowler.Wickets += 1;
                    }
                }
            }
        }

        var battingScorecard = batterStats.Values
            .OrderBy(batter => batter.BattedPosition ?? int.MaxValue)
            .ThenBy(batter => batter.Order)
            .Select(batter => new LiveBatterState
            {
                PlayerId = ResolveCricsheetPlayerId(teamPlayerIds, fallbackPlayerIds, battingTeamName, batter.Name),
                PlayerName = batter.Name,
                Runs = batter.Runs,
                Balls = batter.Balls,
                Fours = batter.Fours,
                Sixes = batter.Sixes,
                StrikeRate = batter.Balls == 0 ? 0 : batter.Runs * 100d / batter.Balls,
                IsOut = batter.IsOut,
                HasBatted = batter.BattedPosition.HasValue,
                Dismissal = batter.Dismissal
            })
            .ToList();

        var bowlingScorecard = bowlerStats.Values
            .OrderByDescending(bowler => bowler.Wickets)
            .ThenBy(bowler => bowler.RunsConceded)
            .ThenBy(bowler => bowler.Name, StringComparer.Ordinal)
            .Select(bowler => new LiveBowlerState
            {
                PlayerId = ResolveCricsheetPlayerId(teamPlayerIds, fallbackPlayerIds, bowlingTeamName, bowler.Name),
                PlayerName = bowler.Name,
                Overs = FormatOvers(bowler.LegalBalls, ballsPerOver),
                Maidens = bowler.Maidens,
                RunsConceded = bowler.RunsConceded,
                Wickets = bowler.Wickets,
                Economy = bowler.LegalBalls == 0 ? 0 : bowler.RunsConceded / (bowler.LegalBalls / (double)ballsPerOver)
            })
            .ToList();

        return new InningsScorecardSummary
        {
            InningsId = -inningsNumber,
            InningsNumber = inningsNumber,
            BattingTeamName = battingTeamName,
            BowlingTeamName = bowlingTeamName,
            Runs = totalRuns,
            Wickets = wickets,
            Overs = FormatOvers(legalBalls, ballsPerOver),
            BallsPerOver = ballsPerOver,
            IsComplete = document.Info?.Outcome != null || inningsNumber < document.Innings.Count,
            Extras = totalExtras,
            BattingScorecard = battingScorecard,
            BowlingScorecard = bowlingScorecard,
            FallOfWickets = fallOfWickets
        };
    }

    private static int ResolveCricsheetPlayerId(
        IReadOnlyDictionary<string, Dictionary<string, int>> teamPlayerIds,
        IReadOnlyDictionary<string, int> fallbackPlayerIds,
        string teamName,
        string playerName)
    {
        if (!string.IsNullOrWhiteSpace(teamName)
            && teamPlayerIds.TryGetValue(teamName, out var playersByName)
            && playersByName.TryGetValue(playerName, out var resolvedPlayerId))
        {
            return resolvedPlayerId;
        }

        return fallbackPlayerIds.TryGetValue(playerName, out var fallbackPlayerId) ? fallbackPlayerId : 0;
    }

    private static string BuildCricsheetDismissal(CricsheetWicket wicket, string? bowlerName)
    {
        if (string.IsNullOrWhiteSpace(wicket.Kind))
            return "Out";

        var kind = wicket.Kind.Trim();
        var fielders = wicket.Fielders
            .Select(fielder => string.IsNullOrWhiteSpace(fielder.Name) && fielder.Substitute == true ? "sub" : fielder.Name)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Cast<string>()
            .ToList();

        return Dismissals.Find(kind) switch
        {
            Dismissals.Bowled when !string.IsNullOrWhiteSpace(bowlerName) => $"b {bowlerName}",
            Dismissals.Lbw when !string.IsNullOrWhiteSpace(bowlerName) => $"lbw b {bowlerName}",
            Dismissals.Caught when fielders.Count > 0 && !string.IsNullOrWhiteSpace(bowlerName) => $"c {fielders[0]} b {bowlerName}",
            Dismissals.Stumped when fielders.Count > 0 && !string.IsNullOrWhiteSpace(bowlerName) => $"st {fielders[0]} b {bowlerName}",
            Dismissals.RunOut when fielders.Count > 0 => $"run out ({string.Join(", ", fielders)})",
            Dismissals.RunOut => "run out",
            _ => kind
        };
    }

    private static bool IsCricsheetIllegalDelivery(CricsheetDelivery delivery)
    {
        return (delivery.Extras?.Wides ?? 0) > 0 || (delivery.Extras?.NoBalls ?? 0) > 0;
    }

    private static void ResumeIfRetiredHurt(CricsheetBatterAccumulator batter)
    {
        if (!batter.IsOut)
            batter.Dismissal = null;
    }

    private static string FormatOvers(int legalBalls, int ballsPerOver)
    {
        return $"{legalBalls / ballsPerOver}.{legalBalls % ballsPerOver}";
    }

    private static string FormatCricsheetOver(int? overNumber, CricsheetDelivery delivery, int legalBalls, int ballsPerOver)
    {
        if (overNumber.HasValue)
        {
            var ballNumber = (delivery.Extras?.Wides ?? 0) > 0 || (delivery.Extras?.NoBalls ?? 0) > 0
                ? (legalBalls % ballsPerOver) + 1
                : legalBalls % ballsPerOver == 0 ? ballsPerOver : legalBalls % ballsPerOver;

            return $"{overNumber.Value}.{ballNumber}";
        }

        return FormatOvers(legalBalls, ballsPerOver);
    }

    private sealed class CricsheetBatterAccumulator
    {
        public CricsheetBatterAccumulator(string name, int order)
        {
            Name = name;
            Order = order;
        }

        public string Name { get; }
        public int Order { get; }
        public int? BattedPosition { get; set; }
        public int Runs { get; set; }
        public int Balls { get; set; }
        public int Fours { get; set; }
        public int Sixes { get; set; }
        public bool IsOut { get; set; }
        public string? Dismissal { get; set; }
    }

    private sealed class CricsheetBowlerAccumulator
    {
        public CricsheetBowlerAccumulator(string name)
        {
            Name = name;
        }

        public string Name { get; }
        public int LegalBalls { get; set; }
        public int Maidens { get; set; }
        public int RunsConceded { get; set; }
        public int Wickets { get; set; }
        public int CurrentOverRuns { get; set; }
    }
}
