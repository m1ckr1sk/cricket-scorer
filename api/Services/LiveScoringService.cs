namespace WebApi.Services;

using System.Text.Json;
using WebApi.Entities;
using WebApi.Helpers;
using WebApi.Models.Matches;
using WebApi.Repositories;

public interface ILiveScoringService
{
    Task<LiveScoreResponse> GetLive(int id);
    Task<MatchSummaryResponse> GetSummary(int id);
    Task<LiveScoreResponse> StartInnings(int id, StartLiveInningsRequest model);
    Task<LiveScoreResponse> RecordDelivery(int id, RecordDeliveryRequest model);
    Task<LiveScoreResponse> UndoLastDelivery(int id);
}

public class LiveScoringService : ILiveScoringService
{
    private readonly IMatchRepository _matchRepository;
    private readonly ITeamRepository _teamRepository;
    private readonly IPlayerRepository _playerRepository;
    private readonly ICricsheetService _cricsheetService;
    private readonly IMatchStatusService _matchStatusService;

    public LiveScoringService(
        IMatchRepository matchRepository,
        ITeamRepository teamRepository,
        IPlayerRepository playerRepository,
        ICricsheetService cricsheetService,
        IMatchStatusService matchStatusService)
    {
        _matchRepository = matchRepository;
        _teamRepository = teamRepository;
        _playerRepository = playerRepository;
        _cricsheetService = cricsheetService;
        _matchStatusService = matchStatusService;
    }

    public async Task<LiveScoreResponse> GetLive(int id)
    {
        var context = await LoadLiveContext(id);
        return await BuildLiveResponse(context);
    }

    public async Task<MatchSummaryResponse> GetSummary(int id)
    {
        var context = await LoadLiveContext(id);
        return BuildSummaryResponse(context);
    }

    public async Task<LiveScoreResponse> StartInnings(int id, StartLiveInningsRequest model)
    {
        var context = await LoadLiveContext(id);

        if (context.Match.Status is not ("ReadyToStart" or "InningsBreak" or "Live"))
            throw new AppException("match must be ready before live scoring can start");

        if (context.Innings.Count >= 2)
            throw new AppException("all innings for this match have already been created");

        if (context.Innings.Any(innings => !innings.IsComplete))
            throw new AppException("complete the current innings before starting another");

        var inningsNumber = context.Innings.Count + 1;
        var battingTeamId = inningsNumber == 1
            ? ResolveFirstBattingTeamId(context.Match)
            : context.Innings[0].BowlingTeamId;
        var bowlingTeamId = battingTeamId == context.Match.HomeTeamId
            ? context.Match.AwayTeamId!.Value
            : context.Match.HomeTeamId!.Value;
        var battingSelections = GetPlayingXi(context.Selections, battingTeamId);

        if (!model.StrikerId.HasValue || !model.NonStrikerId.HasValue)
            throw new AppException("select both opening batters");

        if (model.StrikerId == model.NonStrikerId)
            throw new AppException("opening batters must be different players");

        var battingOrder = battingSelections.Select(selection => selection.PlayerId).ToList();
        EnsurePlayerInLineup(model.StrikerId.Value, battingOrder, "striker");
        EnsurePlayerInLineup(model.NonStrikerId.Value, battingOrder, "non-striker");

        var innings = new MatchInnings
        {
            MatchId = id,
            InningsNumber = inningsNumber,
            BattingTeamId = battingTeamId,
            BowlingTeamId = bowlingTeamId,
            Runs = 0,
            Wickets = 0,
            Overs = 0,
            Extras = 0,
            OpeningStrikerPlayerId = model.StrikerId,
            OpeningNonStrikerPlayerId = model.NonStrikerId,
            StrikerPlayerId = model.StrikerId,
            NonStrikerPlayerId = model.NonStrikerId,
            BattingOrderJson = JsonSerializer.Serialize(battingOrder),
            IsComplete = false
        };

        innings.InningsId = await _matchRepository.CreateInnings(innings);

        var battingTeamName = context.TeamsById[battingTeamId].Name ?? string.Empty;
        var cricsheetJson = _cricsheetService.SyncDocumentForInnings(
            context.Match.CricsheetJson,
            inningsNumber,
            battingTeamName,
            context.Match,
            context.Selections,
            context.TeamsById,
            context.PlayersById);
        await _matchRepository.UpdateCricsheetJson(id, cricsheetJson);

        await _matchRepository.UpdateStatus(id, "Live", null);

        return await GetLive(id);
    }

    public async Task<LiveScoreResponse> RecordDelivery(int id, RecordDeliveryRequest model)
    {
        var context = await LoadLiveContext(id);
        var currentInnings = context.Innings.LastOrDefault(innings => !innings.IsComplete);

        if (currentInnings == null)
            throw new AppException("start an innings before recording scoring events");

        var battingSelections = GetPlayingXi(context.Selections, currentInnings.BattingTeamId);
        var bowlingSelections = GetPlayingXi(context.Selections, currentInnings.BowlingTeamId);
        var deliveries = context.DeliveriesByInnings[currentInnings.InningsId];
        int? targetRuns = currentInnings.InningsNumber == 2 ? context.Innings[0].Runs + 1 : null;
        var computation = LiveScoringEngine.Compute(
            currentInnings,
            deliveries,
            battingSelections,
            context.PlayersById,
            context.TeamsById[currentInnings.BattingTeamId].Name ?? string.Empty,
            context.TeamsById[currentInnings.BowlingTeamId].Name ?? string.Empty,
            context.Match.OversPerInnings ?? 20,
            targetRuns);

        if (computation.State.IsComplete)
            throw new AppException("the current innings is already complete");

        var striker = computation.State.Striker?.PlayerId
            ?? throw new AppException("the current innings does not have an active striker");

        var bowlerId = ResolveBowlerId(model, computation, bowlingSelections.Select(selection => selection.PlayerId).ToHashSet());

        var normalizedEventType = (model.EventType ?? string.Empty).Trim();
        var delivery = BuildDelivery(model, normalizedEventType, currentInnings.InningsId, striker, bowlerId, computation);

        if (delivery.DismissedBatsmanId.HasValue && computation.RemainingBatters.Count == 0)
        {
            delivery.IncomingBatterId = null;
        }

        if (delivery.DismissedBatsmanId.HasValue && delivery.IncomingBatterId.HasValue)
        {
            EnsurePlayerInLineup(delivery.IncomingBatterId.Value, computation.RemainingBatters, "incoming batter");
        }

        var legalBalls = computation.LegalBalls;
        delivery.OverNumber = legalBalls / 6 + 1;
        delivery.BallNumber = computation.State.RequiresBowlerSelection ? 1 : computation.State.LegalBallsInCurrentOver + 1;

        await _matchRepository.AddDelivery(delivery);

        var nonStrikerId = computation.State.NonStriker?.PlayerId;

        var updatedDeliveries = (await _matchRepository.GetDeliveries(currentInnings.InningsId)).ToList();
        var updatedComputation = LiveScoringEngine.Compute(
            currentInnings,
            updatedDeliveries,
            battingSelections,
            context.PlayersById,
            context.TeamsById[currentInnings.BattingTeamId].Name ?? string.Empty,
            context.TeamsById[currentInnings.BowlingTeamId].Name ?? string.Empty,
            context.Match.OversPerInnings ?? 20,
            targetRuns);

        await _matchRepository.UpdateInnings(updatedComputation.UpdatedInnings);
        await _matchStatusService.UpdateMatchStatusAfterScoring(context.Match, context.Innings, updatedComputation.State);

        var updatedMatch = await _matchRepository.GetById(id);
        if (updatedMatch != null)
        {
            var updatedCricsheetJson = _cricsheetService.AppendDelivery(
                updatedMatch.CricsheetJson,
                currentInnings.InningsNumber,
                delivery,
                nonStrikerId,
                context.PlayersById,
                updatedComputation.State.IsComplete && updatedComputation.State.InningsNumber == 2 ? updatedComputation.State : null,
                context.Innings.Count > 0 ? context.Innings[0].Runs : null);

            if (!string.IsNullOrWhiteSpace(updatedCricsheetJson))
                await _matchRepository.UpdateCricsheetJson(id, updatedCricsheetJson);
        }

        return await GetLive(id);
    }

    public async Task<LiveScoreResponse> UndoLastDelivery(int id)
    {
        var context = await LoadLiveContext(id);
        var latestInnings = context.Innings.LastOrDefault();

        if (latestInnings == null)
            throw new AppException("there is no live scoring data to undo");

        var deliveries = context.DeliveriesByInnings[latestInnings.InningsId];

        if (deliveries.Count == 0)
            throw new AppException("there is no recorded delivery to undo");

        await _matchRepository.DeleteLastDelivery(latestInnings.InningsId);

        var updatedDeliveries = (await _matchRepository.GetDeliveries(latestInnings.InningsId)).ToList();
        var battingSelections = GetPlayingXi(context.Selections, latestInnings.BattingTeamId);
        int? targetRuns = latestInnings.InningsNumber == 2 ? context.Innings[0].Runs + 1 : null;
        var updatedComputation = LiveScoringEngine.Compute(
            latestInnings,
            updatedDeliveries,
            battingSelections,
            context.PlayersById,
            context.TeamsById[latestInnings.BattingTeamId].Name ?? string.Empty,
            context.TeamsById[latestInnings.BowlingTeamId].Name ?? string.Empty,
            context.Match.OversPerInnings ?? 20,
            targetRuns);

        await _matchRepository.UpdateInnings(updatedComputation.UpdatedInnings);
        await _matchStatusService.UpdateMatchStatusAfterUndo(context.Match, context.Innings, updatedComputation.State);

        var updatedCricsheetJson = _cricsheetService.RemoveLastDelivery(context.Match.CricsheetJson, latestInnings.InningsNumber);
        if (!string.IsNullOrWhiteSpace(updatedCricsheetJson))
            await _matchRepository.UpdateCricsheetJson(id, updatedCricsheetJson);

        return await GetLive(id);
    }

    private static BallDelivery BuildDelivery(
        RecordDeliveryRequest model,
        string eventType,
        int inningsId,
        int strikerId,
        int bowlerId,
        LiveScoringEngine.Computation computation)
    {
        return eventType.ToLowerInvariant() switch
        {
            "runs" => new BallDelivery
            {
                InningsId = inningsId,
                BatsmanId = strikerId,
                BowlerId = bowlerId,
                RunsScored = ValidateScoringRuns(model.Runs),
                Extras = null,
                ExtraRuns = 0,
                IsLegalDelivery = true
            },
            "wide" => new BallDelivery
            {
                InningsId = inningsId,
                BatsmanId = strikerId,
                BowlerId = bowlerId,
                RunsScored = 0,
                Extras = "Wide",
                ExtraRuns = ValidateExtraRuns(model.Runs),
                IsLegalDelivery = false
            },
            "noball" => new BallDelivery
            {
                InningsId = inningsId,
                BatsmanId = strikerId,
                BowlerId = bowlerId,
                RunsScored = 0,
                Extras = "NoBall",
                ExtraRuns = ValidateExtraRuns(model.Runs),
                IsLegalDelivery = false
            },
            "bye" => new BallDelivery
            {
                InningsId = inningsId,
                BatsmanId = strikerId,
                BowlerId = bowlerId,
                RunsScored = 0,
                Extras = "Bye",
                ExtraRuns = ValidateExtraRuns(model.Runs),
                IsLegalDelivery = true
            },
            "legbye" => new BallDelivery
            {
                InningsId = inningsId,
                BatsmanId = strikerId,
                BowlerId = bowlerId,
                RunsScored = 0,
                Extras = "LegBye",
                ExtraRuns = ValidateExtraRuns(model.Runs),
                IsLegalDelivery = true
            },
            "wicket" => new BallDelivery
            {
                InningsId = inningsId,
                BatsmanId = strikerId,
                BowlerId = bowlerId,
                RunsScored = 0,
                Extras = null,
                ExtraRuns = 0,
                IsLegalDelivery = true,
                DismissalType = string.IsNullOrWhiteSpace(model.DismissalType) ? "Bowled" : model.DismissalType.Trim(),
                DismissedBatsmanId = strikerId,
                IncomingBatterId = computation.State.Wickets >= 9 ? null : model.NextBatterId
            },
            _ => throw new AppException("unsupported scoring event type")
        };
    }

    private static int ResolveFirstBattingTeamId(Match match)
    {
        if (!match.TossWinnerTeamId.HasValue || string.IsNullOrWhiteSpace(match.TossDecision))
            throw new AppException("complete the toss details before starting live scoring");

        if (string.Equals(match.TossDecision, "Bat", StringComparison.OrdinalIgnoreCase))
            return match.TossWinnerTeamId.Value;

        return match.TossWinnerTeamId == match.HomeTeamId
            ? match.AwayTeamId!.Value
            : match.HomeTeamId!.Value;
    }

    private static int ResolveBowlerId(
        RecordDeliveryRequest model,
        LiveScoringEngine.Computation computation,
        HashSet<int> bowlingLineup)
    {
        if (computation.State.RequiresBowlerSelection)
        {
            if (!model.BowlerId.HasValue)
                throw new AppException("select the current bowler before recording the next delivery");

            if (!bowlingLineup.Contains(model.BowlerId.Value))
                throw new AppException("selected bowler is not part of the bowling XI");

            if (computation.CurrentBowlerId.HasValue && model.BowlerId == computation.CurrentBowlerId)
                throw new AppException("select a different bowler to start the next over");

            return model.BowlerId.Value;
        }

        if (model.BowlerId.HasValue && model.BowlerId != computation.CurrentBowlerId)
            throw new AppException("the current over is already in progress with a different bowler");

        return computation.CurrentBowlerId
            ?? throw new AppException("select the current bowler before recording the next delivery");
    }

    private static int ValidateScoringRuns(int? runs)
    {
        if (!runs.HasValue || !new[] { 0, 1, 2, 3, 4, 6 }.Contains(runs.Value))
            throw new AppException("runs must be one of 0, 1, 2, 3, 4, or 6");

        return runs.Value;
    }

    private static int ValidateExtraRuns(int? runs)
    {
        var resolvedRuns = runs ?? 1;
        if (resolvedRuns is < 1 or > 4)
            throw new AppException("extra runs must be between 1 and 4");

        return resolvedRuns;
    }

    private static void EnsurePlayerInLineup(int playerId, IEnumerable<int> lineup, string label)
    {
        if (!lineup.Contains(playerId))
            throw new AppException("selected {0} is not part of the active lineup", label);
    }

    private async Task<LiveScoreResponse> BuildLiveResponse(LiveContext context)
    {
        var computations = new List<LiveScoringEngine.Computation>();

        foreach (var innings in context.Innings)
        {
            var battingSelections = GetPlayingXi(context.Selections, innings.BattingTeamId);
            int? targetRuns = innings.InningsNumber == 2 && context.Innings.Count > 0 ? context.Innings[0].Runs + 1 : null;
            computations.Add(LiveScoringEngine.Compute(
                innings,
                context.DeliveriesByInnings[innings.InningsId],
                battingSelections,
                context.PlayersById,
                context.TeamsById[innings.BattingTeamId].Name ?? string.Empty,
                context.TeamsById[innings.BowlingTeamId].Name ?? string.Empty,
                context.Match.OversPerInnings ?? 20,
                targetRuns));
        }

        var response = new LiveScoreResponse
        {
            Match = context.Match,
            HomeTeamName = context.TeamsById[context.Match.HomeTeamId!.Value].Name ?? string.Empty,
            AwayTeamName = context.TeamsById[context.Match.AwayTeamId!.Value].Name ?? string.Empty,
            CanUndo = context.Innings.LastOrDefault() is { } latestInnings
                && context.DeliveriesByInnings[latestInnings.InningsId].Count > 0,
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
            response.CanStartInnings = string.Equals(context.Match.Status, "ReadyToStart", StringComparison.OrdinalIgnoreCase);
            var battingTeamId = ResolveFirstBattingTeamId(context.Match);
            var bowlingTeamId = battingTeamId == context.Match.HomeTeamId ? context.Match.AwayTeamId!.Value : context.Match.HomeTeamId!.Value;
            response.AvailableBatters = ToPlayerOptions(GetPlayingXi(context.Selections, battingTeamId), context.PlayersById);
            response.AvailableBowlers = ToPlayerOptions(GetPlayingXi(context.Selections, bowlingTeamId), context.PlayersById);
            return response;
        }

        if (computations.Count == 1 && computations[0].State.IsComplete)
        {
            response.CanStartNextInnings = true;
            response.AvailableBatters = ToPlayerOptions(GetPlayingXi(context.Selections, context.Innings[0].BowlingTeamId), context.PlayersById);
            response.AvailableBowlers = ToPlayerOptions(GetPlayingXi(context.Selections, context.Innings[0].BattingTeamId), context.PlayersById);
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
            response.AvailableBowlers = ToPlayerOptions(GetPlayingXi(context.Selections, context.Innings.Last().BowlingTeamId), context.PlayersById);
        }

        return response;
    }

    private MatchSummaryResponse BuildSummaryResponse(LiveContext context)
    {
        var inningsSummaries = new List<InningsScorecardSummary>();

        foreach (var innings in context.Innings)
        {
            var battingSelections = GetPlayingXi(context.Selections, innings.BattingTeamId);
            int? targetRuns = innings.InningsNumber == 2 && context.Innings.Count > 0 ? context.Innings[0].Runs + 1 : null;
            var computation = LiveScoringEngine.Compute(
                innings,
                context.DeliveriesByInnings[innings.InningsId],
                battingSelections,
                context.PlayersById,
                context.TeamsById[innings.BattingTeamId].Name ?? string.Empty,
                context.TeamsById[innings.BowlingTeamId].Name ?? string.Empty,
                context.Match.OversPerInnings ?? 20,
                targetRuns);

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
                BattingScorecard = computation.State.BattingScorecard,
                BowlingScorecard = computation.State.BowlingScorecard,
                FallOfWickets = computation.State.FallOfWickets
            });
        }

        var keyPerformers = BuildKeyPerformers(inningsSummaries);

        return new MatchSummaryResponse
        {
            Match = context.Match,
            HomeTeamName = context.TeamsById.TryGetValue(context.Match.HomeTeamId ?? 0, out var homeTeam) ? homeTeam.Name ?? string.Empty : string.Empty,
            AwayTeamName = context.TeamsById.TryGetValue(context.Match.AwayTeamId ?? 0, out var awayTeam) ? awayTeam.Name ?? string.Empty : string.Empty,
            Innings = inningsSummaries,
            KeyPerformers = keyPerformers
        };
    }

    private static MatchKeyPerformers BuildKeyPerformers(IEnumerable<InningsScorecardSummary> inningsSummaries)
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

    private async Task<LiveContext> LoadLiveContext(int id)
    {
        var match = await _matchRepository.GetById(id);

        if (match == null)
            throw new KeyNotFoundException("match not found");

        var selections = (await _matchRepository.GetSelections(id)).Where(selection => selection.IsPlayingXi).ToList();
        var innings = (await _matchRepository.GetInnings(id)).ToList();
        var teamIds = new[] { match.HomeTeamId, match.AwayTeamId }.Where(teamId => teamId.HasValue).Select(teamId => teamId!.Value).ToHashSet();
        foreach (var inningsEntry in innings)
        {
            teamIds.Add(inningsEntry.BattingTeamId);
            teamIds.Add(inningsEntry.BowlingTeamId);
        }

        var teamsById = new Dictionary<int, Team>();
        foreach (var teamId in teamIds)
        {
            teamsById[teamId] = await _teamRepository.GetById(teamId);
        }

        var playerIds = selections.Select(selection => selection.PlayerId).ToHashSet();
        foreach (var inningsEntry in innings)
        {
            if (inningsEntry.OpeningStrikerPlayerId.HasValue) playerIds.Add(inningsEntry.OpeningStrikerPlayerId.Value);
            if (inningsEntry.OpeningNonStrikerPlayerId.HasValue) playerIds.Add(inningsEntry.OpeningNonStrikerPlayerId.Value);
        }

        var deliveriesByInnings = new Dictionary<int, List<BallDelivery>>();
        foreach (var inningsEntry in innings)
        {
            var deliveries = (await _matchRepository.GetDeliveries(inningsEntry.InningsId)).ToList();
            deliveriesByInnings[inningsEntry.InningsId] = deliveries;

            foreach (var delivery in deliveries)
            {
                playerIds.Add(delivery.BatsmanId);
                playerIds.Add(delivery.BowlerId);
                if (delivery.DismissedBatsmanId.HasValue) playerIds.Add(delivery.DismissedBatsmanId.Value);
                if (delivery.IncomingBatterId.HasValue) playerIds.Add(delivery.IncomingBatterId.Value);
                if (delivery.FielderId.HasValue) playerIds.Add(delivery.FielderId.Value);
            }
        }

        var playersById = new Dictionary<int, Player>();
        foreach (var playerId in playerIds)
        {
            playersById[playerId] = await _playerRepository.GetById(playerId);
        }

        return new LiveContext(match, selections, innings, deliveriesByInnings, teamsById, playersById);
    }

    private static List<MatchTeamSelection> GetPlayingXi(IEnumerable<MatchTeamSelection> selections, int teamId)
    {
        return selections
            .Where(selection => selection.TeamId == teamId && selection.IsPlayingXi)
            .ToList();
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

    private sealed record LiveContext(
        Match Match,
        List<MatchTeamSelection> Selections,
        List<MatchInnings> Innings,
        Dictionary<int, List<BallDelivery>> DeliveriesByInnings,
        Dictionary<int, Team> TeamsById,
        Dictionary<int, Player> PlayersById);
}
