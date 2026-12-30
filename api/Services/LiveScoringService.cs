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
    Task<LiveScoreResponse> UpdateStriker(int id, UpdateStrikerRequest model);
    Task<LiveScoreResponse> UpdateMatchControl(int id, MatchControlRequest model);
    Task<LiveScoreResponse> UndoLastDelivery(int id, UndoRequest? model);
}

public class LiveScoringService : ILiveScoringService
{
    /// <summary>More than batters can realistically run off one ball, even with overthrows.</summary>
    private const int MaxExtraRuns = 10;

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

        // A repeat of the request that started this innings.
        if (context.Innings.LastOrDefault() is { IsComplete: false } latest
            && context.DeliveriesByInnings[latest.InningsId].Count == 0
            && latest.OpeningStrikerPlayerId == model.StrikerId
            && latest.OpeningNonStrikerPlayerId == model.NonStrikerId)
        {
            return await BuildLiveResponse(context);
        }

        EnsureInPlay(context.Match, "starting an innings");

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

        if (await _matchRepository.CreateInnings(innings) == null)
            return await GetLive(id);

        var cricsheetJson = _cricsheetService.SyncDocumentForInnings(
            context.Match.CricsheetJson,
            inningsNumber,
            battingTeamId,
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

        // Checked first, because the delivery may have ended the innings or the match.
        if (model.RequestId.HasValue
            && context.DeliveriesByInnings.Values.Any(deliveries => deliveries.Any(delivery => delivery.RequestId == model.RequestId)))
        {
            return await BuildLiveResponse(context);
        }

        if (model.AfterDeliveryId.HasValue && model.AfterDeliveryId != (GetLastDeliveryId(context) ?? 0))
            throw new ConflictException("the score has changed since; check it and try again");

        EnsureInPlay(context.Match, "recording deliveries");

        var rules = context.Match.MatchRules;
        var currentInnings = context.Innings.LastOrDefault(innings => !innings.IsComplete);

        if (currentInnings == null)
            throw new AppException("start an innings before recording scoring events");

        var bowlingSelections = GetPlayingXi(context.Selections, currentInnings.BowlingTeamId);
        var deliveries = context.DeliveriesByInnings[currentInnings.InningsId];
        var computation = Compute(context, currentInnings, deliveries, currentInnings.StrikerPlayerId);

        if (computation.State.IsComplete)
            throw new AppException("the current innings is already complete");

        var striker = computation.State.Striker?.PlayerId
            ?? throw new AppException("the current innings does not have an active striker");

        var bowlerId = ResolveBowlerId(
            model,
            computation,
            bowlingSelections.Select(selection => selection.PlayerId).ToHashSet(),
            rules,
            context.Match.OversPerInnings ?? 20);

        var normalizedEventType = (model.EventType ?? string.Empty).Trim();
        var delivery = BuildDelivery(
            model,
            normalizedEventType,
            currentInnings.InningsId,
            striker,
            bowlerId,
            computation,
            rules,
            context.Match.OversPerInnings ?? 20);

        var bowlingLineup = bowlingSelections.Select(selection => selection.PlayerId).ToHashSet();
        if (new[] { delivery.FielderId, delivery.SecondFielderId }.OfType<int>().Any(fielderId => !bowlingLineup.Contains(fielderId)))
            throw new AppException("fielders must be playing for the bowling side");

        ApplyBatterRetirementLimits(delivery, computation, rules, model);

        if (delivery.DismissedBatsmanId.HasValue && computation.RemainingBatters.Count == 0)
        {
            delivery.IncomingBatterId = null;
        }

        if (delivery.DismissedBatsmanId.HasValue)
        {
            if (delivery.IncomingBatterId.HasValue)
                EnsurePlayerInLineup(delivery.IncomingBatterId.Value, computation.RemainingBatters, "incoming batter");

            // Nobody comes in when the innings ends with this ball.
            if (Compute(context, currentInnings, [.. deliveries, delivery], chosenStrikerId: null).State.IsComplete)
                delivery.IncomingBatterId = null;
            else if (!delivery.IncomingBatterId.HasValue && computation.HasBattersYetToBat)
                throw new AppException(Dismissals.IsRetirement(delivery.DismissalType)
                    ? "select the next batter when a batter retires"
                    : "select the next batter after a wicket");
        }

        if (model.NextStrikerId.HasValue)
        {
            var next = Compute(context, currentInnings, [.. deliveries, delivery], chosenStrikerId: null).State;
            if (!next.IsComplete && model.NextStrikerId != next.Striker?.PlayerId && model.NextStrikerId != next.NonStriker?.PlayerId)
                throw new AppException("the batter facing the next ball must be at the crease");
        }

        var legalBalls = computation.LegalBalls;
        delivery.OverNumber = legalBalls / rules.BallsPerOver + 1;
        delivery.BallNumber = computation.State.RequiresBowlerSelection ? 1 : computation.State.LegalBallsInCurrentOver + 1;

        delivery.RequestId = model.RequestId;

        // Already saved by a request that did not wait for the lock, as from the version a deploy is replacing.
        if (await _matchRepository.AddDelivery(delivery) == null)
            return await GetLive(id);

        var nonStrikerId = computation.State.NonStriker?.PlayerId;

        var updatedDeliveries = (await _matchRepository.GetDeliveries(currentInnings.InningsId)).ToList();
        // The delivery just added already says who faced it.
        var updatedComputation = Compute(context, currentInnings, updatedDeliveries, model.NextStrikerId);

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
                rules.NoBallRunsValue,
                updatedComputation.State.IsComplete && updatedComputation.State.InningsNumber == 2 ? updatedComputation.State : null,
                context.Innings.Count > 0 ? context.Innings[0].Runs : null);

            if (!string.IsNullOrWhiteSpace(updatedCricsheetJson))
                await _matchRepository.UpdateCricsheetJson(id, updatedCricsheetJson);
        }

        return await GetLive(id);
    }

    public async Task<LiveScoreResponse> UndoLastDelivery(int id, UndoRequest? model)
    {
        var context = await LoadLiveContext(id);
        EnsureNotPaused(context.Match, "undoing a delivery");

        var latestInnings = context.Innings.LastOrDefault();

        if (latestInnings == null)
            throw new AppException("there is no live scoring data to undo");

        if (WasEndedEarly(context))
        {
            if (model?.DeliveryId != null && !model.Reopen)
                throw new AppException("the match has been ended early since; check the score and try again");

            // Ending the match was the last thing done, so that is undone and every delivery stays.
            await _matchRepository.UpdateStatus(id, _matchStatusService.DetermineStatusInPlay(context.Innings), null);
            await _matchRepository.UpdateCricsheetJson(id, _cricsheetService.ClearOutcome(context.Match.CricsheetJson));
            return await GetLive(id);
        }

        // A repeat of the request that reopened the match.
        if (model?.Reopen == true)
            return await BuildLiveResponse(context);

        var deliveries = context.DeliveriesByInnings[latestInnings.InningsId];
        var lastDelivery = deliveries.LastOrDefault();

        if (model?.DeliveryId is { } deliveryId && deliveryId != lastDelivery?.BallId)
        {
            if (context.DeliveriesByInnings.Values.Any(recorded => recorded.Any(delivery => delivery.BallId == deliveryId)))
                throw new AppException("the match has moved on since; check the score and try again");

            // A repeat of the request that removed it.
            return await BuildLiveResponse(context);
        }

        if (lastDelivery == null)
            throw new AppException("there is no recorded delivery to undo");

        if (!await _matchRepository.DeleteDelivery(lastDelivery.BallId))
            return await GetLive(id);

        var updatedDeliveries = (await _matchRepository.GetDeliveries(latestInnings.InningsId)).ToList();
        // Whoever faced the removed delivery is back on strike.
        var updatedComputation = Compute(context, latestInnings, updatedDeliveries, deliveries[^1].BatsmanId);

        await _matchRepository.UpdateInnings(updatedComputation.UpdatedInnings);
        await _matchStatusService.UpdateMatchStatusAfterUndo(context.Match, context.Innings, updatedComputation.State);

        var updatedCricsheetJson = _cricsheetService.RemoveLastDelivery(
            context.Match.CricsheetJson,
            latestInnings.InningsNumber,
            deliveries[^1],
            context.PlayersById);
        if (!string.IsNullOrWhiteSpace(updatedCricsheetJson))
            await _matchRepository.UpdateCricsheetJson(id, updatedCricsheetJson);

        return await GetLive(id);
    }

    public async Task<LiveScoreResponse> UpdateStriker(int id, UpdateStrikerRequest model)
    {
        var context = await LoadLiveContext(id);
        EnsureInPlay(context.Match, "changing strike");

        var currentInnings = context.Innings.LastOrDefault(innings => !innings.IsComplete);

        if (currentInnings == null)
            throw new AppException("there is no active innings to update");

        var strikerId = model.StrikerId
            ?? throw new AppException("select the batter who should be on strike");

        if (!currentInnings.StrikerPlayerId.HasValue || !currentInnings.NonStrikerPlayerId.HasValue)
            throw new AppException("both batters must be available to change strike");

        var isCurrentPair = strikerId == currentInnings.StrikerPlayerId.Value
            || strikerId == currentInnings.NonStrikerPlayerId.Value;
        if (!isCurrentPair)
            throw new AppException("selected striker must be one of the current batters");

        if (strikerId != currentInnings.StrikerPlayerId.Value)
        {
            (currentInnings.StrikerPlayerId, currentInnings.NonStrikerPlayerId) =
                (currentInnings.NonStrikerPlayerId, currentInnings.StrikerPlayerId);

            await _matchRepository.UpdateInnings(currentInnings);
        }

        return await GetLive(id);
    }

    public async Task<LiveScoreResponse> UpdateMatchControl(int id, MatchControlRequest model)
    {
        var context = await LoadLiveContext(id);
        var match = context.Match;

        var action = (model.Action ?? string.Empty).Trim();
        var reason = (model.Reason ?? string.Empty).Trim();

        if (reason.Length == 0 && !action.Equals("resume", StringComparison.OrdinalIgnoreCase))
            throw new AppException("enter a reason before updating match control");

        if (action.Equals("pause", StringComparison.OrdinalIgnoreCase))
        {
            if (string.Equals(match.Status, "Completed", StringComparison.OrdinalIgnoreCase))
                throw new AppException("completed matches cannot be paused");

            if (string.Equals(match.Status, "Paused", StringComparison.OrdinalIgnoreCase))
                throw new AppException("the match is already paused; use resume to continue");

            if (match.Status is not ("Live" or "InningsBreak") || context.Innings.Count == 0)
                throw new AppException("only matches in progress can be paused");

            await _matchRepository.UpdateStatus(id, "Paused", null, reason);
            return await GetLive(id);
        }

        if (action.Equals("resume", StringComparison.OrdinalIgnoreCase))
        {
            if (!string.Equals(match.Status, "Paused", StringComparison.OrdinalIgnoreCase))
                throw new AppException("only paused matches can be resumed");

            // Before this was checked, a match could be paused without having started.
            var status = context.Innings.Count == 0
                ? _matchStatusService.DetermineStatus(match, context.Selections)
                : _matchStatusService.DetermineStatusInPlay(context.Innings);
            await _matchRepository.UpdateStatus(id, status, null);
            return await GetLive(id);
        }

        if (action.Equals("end", StringComparison.OrdinalIgnoreCase))
        {
            if (match.Status == "Completed")
                throw new AppException("the match has already finished");

            if (match.Status == "Draft")
                throw new AppException("complete the match setup before ending the match");

            await _matchRepository.UpdateStatus(id, "Completed", $"Ended early: {reason}");

            var noResultJson = _cricsheetService.RecordNoResult(match.CricsheetJson);
            if (noResultJson != match.CricsheetJson)
                await _matchRepository.UpdateCricsheetJson(id, noResultJson);

            return await GetLive(id);
        }

        throw new AppException("unsupported match control action");
    }

    private static void EnsureInPlay(Match match, string action)
    {
        EnsureNotPaused(match, action);

        if (match.Status == "Completed")
            throw new AppException("the match has finished; undo to reopen it before {0}", action);
    }

    private static void EnsureNotPaused(Match match, string action)
    {
        if (match.Status == "Paused")
            throw new AppException("the match is paused; resume the game before {0}", action);
    }

    private static int? GetLastDeliveryId(LiveContext context)
        => context.Innings.Count == 0
            ? null
            : context.DeliveriesByInnings[context.Innings[^1].InningsId].LastOrDefault()?.BallId;

    private static bool WasEndedEarly(LiveContext context)
        => context.Match.Status == "Completed"
            && context.Innings.Count > 0
            && !(context.Innings.Count == 2 && context.Innings[1].IsComplete);

    private static BallDelivery BuildDelivery(
        RecordDeliveryRequest model,
        string eventType,
        int inningsId,
        int strikerId,
        int bowlerId,
        LiveScoringEngine.Computation computation,
        MatchRulesSettings rules,
        int oversPerInnings)
    {
        var legalBallsBeforeDelivery = computation.LegalBalls;
        var shouldRebowlWide = ShouldRebowlExtra("wide", rules, legalBallsBeforeDelivery, oversPerInnings);
        var shouldRebowlNoBall = ShouldRebowlExtra("noball", rules, legalBallsBeforeDelivery, oversPerInnings);

        var noBallAdditionalType = ResolveNoBallAdditionalType(model.NoBallAdditionalType);
        var isWicketEvent = eventType.Equals("wicket", StringComparison.OrdinalIgnoreCase);

        var delivery = eventType.ToLowerInvariant() switch
        {
            // A wicket is a ball like any other, usually with no runs.
            "runs" or "wicket" => new BallDelivery
            {
                InningsId = inningsId,
                BatsmanId = strikerId,
                BowlerId = bowlerId,
                RunsScored = ValidateScoringRuns(isWicketEvent ? model.Runs ?? 0 : model.Runs),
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
                ExtraRuns = rules.WideRunsValue + ValidateAdditionalExtraRuns(model.Runs),
                IsLegalDelivery = !shouldRebowlWide
            },
            "noball" => new BallDelivery
            {
                InningsId = inningsId,
                BatsmanId = strikerId,
                BowlerId = bowlerId,
                RunsScored = noBallAdditionalType == "Runs" ? ValidateAdditionalExtraRuns(model.Runs) : 0,
                Extras = "NoBall",
                ExtraRuns = noBallAdditionalType == "Byes"
                    ? rules.NoBallRunsValue + ValidateAdditionalExtraRuns(model.Runs)
                    : rules.NoBallRunsValue,
                IsLegalDelivery = !shouldRebowlNoBall
            },
            "bye" => new BallDelivery
            {
                InningsId = inningsId,
                BatsmanId = strikerId,
                BowlerId = bowlerId,
                RunsScored = 0,
                Extras = "Bye",
                ExtraRuns = ValidateExtraRuns(model.Runs, 1),
                IsLegalDelivery = true
            },
            "legbye" => new BallDelivery
            {
                InningsId = inningsId,
                BatsmanId = strikerId,
                BowlerId = bowlerId,
                RunsScored = 0,
                Extras = "LegBye",
                ExtraRuns = ValidateExtraRuns(model.Runs, 1),
                IsLegalDelivery = true
            },
            _ => throw new AppException("unsupported scoring event type")
        };

        if (isWicketEvent || !string.IsNullOrWhiteSpace(model.DismissalType))
            AddDismissal(delivery, model, computation);
        else if (model.DismissedBatterId.HasValue)
            throw new AppException("select how the batter was out");

        return delivery;
    }

    private static void AddDismissal(BallDelivery delivery, RecordDeliveryRequest model, LiveScoringEngine.Computation computation)
    {
        var kind = string.IsNullOrWhiteSpace(model.DismissalType)
            ? "Bowled"
            : Dismissals.Find(model.DismissalType) ?? throw new AppException("unknown dismissal type");

        if (!Dismissals.IsPossibleOff(delivery.Extras, kind))
            throw new AppException("a batter cannot be out {0} off this type of delivery", kind.ToLowerInvariant());

        if (model.Runs > 0 && !Dismissals.AllowsRuns(kind))
            throw new AppException("runs cannot be recorded when a batter is out {0}", kind.ToLowerInvariant());

        var batterOutId = model.DismissedBatterId ?? delivery.BatsmanId;
        if (batterOutId != delivery.BatsmanId)
        {
            if (batterOutId != computation.State.NonStriker?.PlayerId)
                throw new AppException("the batter who is out must be at the crease");

            if (!Dismissals.CanBeNonStriker(kind))
                throw new AppException("the non-striker cannot be out {0}", kind.ToLowerInvariant());
        }

        // Retiring hurt happens between balls, so it uses up neither a ball nor a wicket.
        if (Dismissals.IsRetiredNotOut(kind))
            delivery.IsLegalDelivery = false;

        delivery.DismissalType = kind;
        delivery.DismissedBatsmanId = batterOutId;
        delivery.IncomingBatterId = model.NextBatterId;
        delivery.FielderId = model.FielderId;
        delivery.SecondFielderId = model.SecondFielderId;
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
        HashSet<int> bowlingLineup,
        MatchRulesSettings rules,
        int oversPerInnings)
    {
        if (computation.State.RequiresBowlerSelection)
        {
            if (!model.BowlerId.HasValue)
                throw new AppException("select the current bowler before recording the next delivery");

            if (!bowlingLineup.Contains(model.BowlerId.Value))
                throw new AppException("selected bowler is not part of the bowling XI");

            if (model.BowlerId == computation.State.PreviousBowlerId)
                throw new AppException("select a different bowler to start the next over");

            if (rules.BowlerOverLimit.HasValue
                && HasBowlerReachedLimit(model.BowlerId.Value, computation.State.BowlingScorecard, rules.BallsPerOver, rules.BowlerOverLimit.Value))
            {
                throw new AppException("selected bowler has reached the over limit");
            }

            return model.BowlerId.Value;
        }

        if (model.BowlerId.HasValue && model.BowlerId != computation.CurrentBowlerId)
            throw new AppException("the current over is already in progress with a different bowler");

        return computation.CurrentBowlerId
            ?? throw new AppException("select the current bowler before recording the next delivery");
    }

    private static int ValidateScoringRuns(int? runs)
    {
        if (runs is not (>= 0 and <= 6))
            throw new AppException("runs must be between 0 and 6");

        return runs.Value;
    }

    private static int ValidateExtraRuns(int? runs, int minimumValue)
    {
        var resolvedRuns = runs ?? minimumValue;
        if (resolvedRuns < minimumValue)
            throw new AppException("extra runs must be at least {0}", minimumValue);

        if (resolvedRuns > MaxExtraRuns)
            throw new AppException("extra runs cannot be more than {0}", MaxExtraRuns);

        return resolvedRuns;
    }

    private static int ValidateAdditionalExtraRuns(int? runs)
    {
        var additionalRuns = runs ?? 0;
        if (additionalRuns < 0)
            throw new AppException("additional runs cannot be negative");

        if (additionalRuns > MaxExtraRuns)
            throw new AppException("additional runs cannot be more than {0}", MaxExtraRuns);

        return additionalRuns;
    }

    private static string ResolveNoBallAdditionalType(string? noBallAdditionalType)
    {
        if (string.IsNullOrWhiteSpace(noBallAdditionalType))
            return "Runs";

        if (noBallAdditionalType.Equals("Runs", StringComparison.OrdinalIgnoreCase))
            return "Runs";

        if (noBallAdditionalType.Equals("Byes", StringComparison.OrdinalIgnoreCase))
            return "Byes";

        throw new AppException("no-ball additional runs type must be Runs or Byes");
    }

    private static bool ShouldRebowlExtra(string eventType, MatchRulesSettings rules, int legalBallsBeforeDelivery, int oversPerInnings)
    {
        var isLastOver = legalBallsBeforeDelivery / rules.BallsPerOver + 1 >= oversPerInnings;

        if (eventType.Equals("wide", StringComparison.OrdinalIgnoreCase))
        {
            if (rules.RebowlWides)
                return true;

            return rules.RebowlWidesInLastOverOnly && isLastOver;
        }

        if (eventType.Equals("noball", StringComparison.OrdinalIgnoreCase))
        {
            if (rules.RebowlNoBalls)
                return true;

            return rules.RebowlNoBallsInLastOverOnly && isLastOver;
        }

        return false;
    }

    private static bool HasBowlerReachedLimit(int bowlerId, IEnumerable<LiveBowlerState> bowlingScorecard, int ballsPerOver, int overLimit)
    {
        var bowler = bowlingScorecard.FirstOrDefault(entry => entry.PlayerId == bowlerId);
        if (bowler == null)
            return false;

        var legalBalls = ParseOversToBalls(bowler.Overs, ballsPerOver);
        return legalBalls >= overLimit * ballsPerOver;
    }

    private static int ParseOversToBalls(string overs, int ballsPerOver)
    {
        var parts = overs.Split('.');
        if (parts.Length != 2)
            return 0;

        if (!int.TryParse(parts[0], out var completedOvers) || !int.TryParse(parts[1], out var ballsInCurrentOver))
            return 0;

        return completedOvers * ballsPerOver + ballsInCurrentOver;
    }

    private static void ApplyBatterRetirementLimits(
        BallDelivery delivery,
        LiveScoringEngine.Computation computation,
        MatchRulesSettings rules,
        RecordDeliveryRequest model)
    {
        // Only one batter can leave on a ball, so a striker who also reached a limit retires after their next one.
        if (delivery.DismissedBatsmanId.HasValue)
            return;

        var striker = computation.State.Striker;
        if (striker == null)
            return;

        var projectedRuns = striker.Runs + delivery.RunsScored;
        var projectedBalls = striker.Balls + (LiveScoringEngine.CountsAsBallFaced(delivery) ? 1 : 0);

        var reachedBallsLimit = rules.MaxBallsPerBatter.HasValue && projectedBalls >= rules.MaxBallsPerBatter.Value;
        var reachedRunsLimit = rules.MaxRunsPerBatter.HasValue && projectedRuns >= rules.MaxRunsPerBatter.Value;

        if (!(reachedBallsLimit || reachedRunsLimit))
            return;

        if (rules.LastManStanding && computation.RemainingBatters.Count == 0)
            return;

        if (computation.RemainingBatters.Count > 0
            && model.NextBatterId.HasValue
            && !computation.RemainingBatters.Contains(model.NextBatterId.Value))
        {
            throw new AppException("selected next batter is not available");
        }

        delivery.DismissalType = "Retired out";
        delivery.DismissedBatsmanId = striker.PlayerId;
        delivery.IncomingBatterId = model.NextBatterId;
        delivery.OtherDetails = reachedBallsLimit && reachedRunsLimit
            ? "Retired out (max balls and max runs reached)"
            : reachedBallsLimit
                ? "Retired out (max balls reached)"
                : "Retired out (max runs reached)";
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
            computations.Add(Compute(context, innings, context.DeliveriesByInnings[innings.InningsId], innings.StrikerPlayerId));
        }

        var response = new LiveScoreResponse
        {
            Match = context.Match,
            HomeTeamName = context.TeamsById[context.Match.HomeTeamId!.Value].Name ?? string.Empty,
            AwayTeamName = context.TeamsById[context.Match.AwayTeamId!.Value].Name ?? string.Empty,
            EndedEarly = WasEndedEarly(context),
            LastDeliveryId = GetLastDeliveryId(context),
            CanUndo = context.Match.Status != "Paused"
                && context.Innings.LastOrDefault() is { } latestInnings
                && (WasEndedEarly(context) || context.DeliveriesByInnings[latestInnings.InningsId].Count > 0),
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
            if (context.Match.Status == "Completed")
                return response;

            response.CanStartInnings = string.Equals(context.Match.Status, "ReadyToStart", StringComparison.OrdinalIgnoreCase);
            var battingTeamId = ResolveFirstBattingTeamId(context.Match);
            var bowlingTeamId = battingTeamId == context.Match.HomeTeamId ? context.Match.AwayTeamId!.Value : context.Match.HomeTeamId!.Value;
            response.AvailableBatters = ToPlayerOptions(GetPlayingXi(context.Selections, battingTeamId), context.PlayersById);
            response.AvailableBowlers = ToPlayerOptions(GetPlayingXi(context.Selections, bowlingTeamId), context.PlayersById);
            return response;
        }

        if (computations.Count == 1 && computations[0].State.IsComplete)
        {
            response.CanStartNextInnings = context.Match.Status is not ("Paused" or "Completed");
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
        if (context.Innings.Count == 0 && !string.IsNullOrWhiteSpace(context.Match.CricsheetJson))
        {
            var cricsheetSummary = CricsheetSummary.Build(context.Match, context.Selections, context.TeamsById, context.PlayersById);
            if (cricsheetSummary != null)
                return cricsheetSummary;
        }

        var inningsSummaries = new List<InningsScorecardSummary>();

        foreach (var innings in context.Innings)
        {
            var computation = Compute(context, innings, context.DeliveriesByInnings[innings.InningsId], innings.StrikerPlayerId);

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

    private static LiveScoringEngine.Computation Compute(
        LiveContext context,
        MatchInnings innings,
        IReadOnlyList<BallDelivery> deliveries,
        int? chosenStrikerId)
    {
        var rules = context.Match.MatchRules;

        return LiveScoringEngine.Compute(
            innings,
            deliveries,
            GetPlayingXi(context.Selections, innings.BattingTeamId),
            context.PlayersById,
            context.TeamsById[innings.BattingTeamId].Name ?? string.Empty,
            context.TeamsById[innings.BowlingTeamId].Name ?? string.Empty,
            context.Match.OversPerInnings ?? 20,
            rules.BallsPerOver,
            rules.WideRunsValue,
            rules.NoBallRunsValue,
            rules.PlayersPerSide,
            rules.LastManStanding,
            targetRuns: innings.InningsNumber == 2 ? context.Innings[0].Runs + 1 : null,
            chosenStrikerId);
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

        var teamsById = await _teamRepository.GetByIds(teamIds);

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
                if (delivery.SecondFielderId.HasValue) playerIds.Add(delivery.SecondFielderId.Value);
            }
        }

        var playersById = await _playerRepository.GetByIds(playerIds);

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
