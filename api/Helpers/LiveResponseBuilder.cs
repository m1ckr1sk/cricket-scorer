using WebApi.Entities;
using WebApi.Models.Matches;

namespace WebApi.Helpers;

/// <summary>Turns a match into what the scoring and summary pages show.</summary>
internal static class LiveResponseBuilder
{
    public static LiveScoreResponse BuildLive(LiveContext context)
    {
        var computations = new List<LiveScoringEngine.Computation>();

        foreach (var innings in context.Innings)
        {
            computations.Add(context.Compute(innings, context.DeliveriesByInnings[innings.InningsId], innings.StrikerPlayerId));
        }

        var response = new LiveScoreResponse
        {
            Match = context.Match,
            HomeTeamName = context.TeamsById[context.Match.HomeTeamId!.Value].Name ?? string.Empty,
            AwayTeamName = context.TeamsById[context.Match.AwayTeamId!.Value].Name ?? string.Empty,
            EndedEarly = context.WasEndedEarly,
            LastDeliveryId = context.LastDeliveryId,
            CanUndo = context.Match.Status != MatchStatus.Paused
                && context.Innings.LastOrDefault() is { } latestInnings
                && (context.WasEndedEarly || context.DeliveriesByInnings[latestInnings.InningsId].Count > 0),
            TargetRuns = computations.Count >= 2 ? computations[0].State.Runs + 1 : null,
            Innings = computations.Select(computation => new LiveInningsSummary
            {
                InningsId = computation.State.InningsId,
                InningsNumber = computation.State.InningsNumber,
                BattingTeamName = computation.State.BattingTeamName,
                BowlingTeamName = computation.State.BowlingTeamName,
                Runs = computation.State.Runs,
                Wickets = computation.State.Wickets,
                Overs = computation.State.Overs,
                Extras = computation.State.Extras,
                IsComplete = computation.State.IsComplete
            }).ToList()
        };

        var currentComputation = computations.LastOrDefault(computation => !computation.State.IsComplete) ?? computations.LastOrDefault();
        response.CurrentInnings = currentComputation?.State;

        if (computations.Count == 0)
        {
            // Rained off, perhaps before the toss, so there is no batting side to offer.
            if (context.Match.Status == MatchStatus.Completed)
                return response;

            response.CanStartInnings = string.Equals(context.Match.Status, MatchStatus.ReadyToStart, StringComparison.OrdinalIgnoreCase);
            var battingTeamId = context.ResolveFirstBattingTeamId();
            var bowlingTeamId = battingTeamId == context.Match.HomeTeamId ? context.Match.AwayTeamId!.Value : context.Match.HomeTeamId!.Value;
            response.AvailableBatters = ToPlayerOptions(context.GetPlayingXi(battingTeamId), context.PlayersById);
            response.AvailableBowlers = ToPlayerOptions(context.GetPlayingXi(bowlingTeamId), context.PlayersById);
            return response;
        }

        if (computations.Count == 1 && computations[0].State.IsComplete)
        {
            response.CanStartNextInnings = context.Match.Status is not (MatchStatus.Paused or MatchStatus.Completed);
            response.AvailableBatters = ToPlayerOptions(context.GetPlayingXi(context.Innings[0].BowlingTeamId), context.PlayersById);
            response.AvailableBowlers = ToPlayerOptions(context.GetPlayingXi(context.Innings[0].BattingTeamId), context.PlayersById);
            return response;
        }

        if (currentComputation != null)
        {
            response.AvailableBatters = currentComputation.RemainingBatters
                .Select(playerId => new LivePlayerOption
                {
                    PlayerId = playerId,
                    PlayerName = context.PlayersById[playerId].Name ?? $"Player {playerId}"
                })
                .ToList();
            response.AvailableBowlers = ToPlayerOptions(context.GetPlayingXi(context.Innings.Last().BowlingTeamId), context.PlayersById);
        }

        return response;
    }

    public static MatchSummaryResponse BuildSummary(LiveContext context)
    {
        if (context.Innings.Count == 0 && !string.IsNullOrWhiteSpace(context.Match.CricsheetJson))
        {
            var cricsheetSummary = CricsheetSummary.Build(context.Match, context.Selections, context.TeamsById, context.PlayersById);
            if (cricsheetSummary != null)
                return cricsheetSummary;
        }

        var inningsSummaries = new List<InningsScorecardSummary>();

        foreach (var innings in context.Innings)
        {
            var computation = context.Compute(innings, context.DeliveriesByInnings[innings.InningsId], innings.StrikerPlayerId);

            inningsSummaries.Add(new InningsScorecardSummary
            {
                InningsId = computation.State.InningsId,
                InningsNumber = computation.State.InningsNumber,
                BattingTeamName = computation.State.BattingTeamName,
                BowlingTeamName = computation.State.BowlingTeamName,
                Runs = computation.State.Runs,
                Wickets = computation.State.Wickets,
                Overs = computation.State.Overs,
                Extras = computation.State.Extras,
                BallsPerOver = context.Match.MatchRules.BallsPerOver,
                IsComplete = computation.State.IsComplete,
                BattingScorecard = computation.State.BattingScorecard,
                BowlingScorecard = computation.State.BowlingScorecard,
                FallOfWickets = computation.State.FallOfWickets
            });
        }

        return new MatchSummaryResponse
        {
            Match = context.Match,
            HomeTeamName = context.TeamsById.TryGetValue(context.Match.HomeTeamId ?? 0, out var homeTeam) ? homeTeam.Name ?? string.Empty : string.Empty,
            AwayTeamName = context.TeamsById.TryGetValue(context.Match.AwayTeamId ?? 0, out var awayTeam) ? awayTeam.Name ?? string.Empty : string.Empty,
            Innings = inningsSummaries,
            KeyPerformers = MatchKeyPerformers.From(inningsSummaries)
        };
    }

    private static List<LivePlayerOption> ToPlayerOptions(IEnumerable<MatchTeamSelection> selections, IReadOnlyDictionary<int, Player> playersById)
    {
        return selections
            .Select(selection => new LivePlayerOption
            {
                PlayerId = selection.PlayerId,
                PlayerName = playersById[selection.PlayerId].Name ?? $"Player {selection.PlayerId}"
            })
            .ToList();
    }
}
