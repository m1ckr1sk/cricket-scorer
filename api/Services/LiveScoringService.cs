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

internal class LiveScoringService : ILiveScoringService
{
    private readonly IMatchRepository _matchRepository;
    private readonly ILiveContextLoader _contextLoader;
    private readonly IMatchStatusService _matchStatusService;

    public LiveScoringService(
        IMatchRepository matchRepository,
        ILiveContextLoader contextLoader,
        IMatchStatusService matchStatusService)
    {
        _matchRepository = matchRepository;
        _contextLoader = contextLoader;
        _matchStatusService = matchStatusService;
    }

    public async Task<LiveScoreResponse> GetLive(int id)
    {
        var context = await _contextLoader.Load(id);
        return LiveResponseBuilder.BuildLive(context);
    }

    public async Task<MatchSummaryResponse> GetSummary(int id)
    {
        var context = await _contextLoader.Load(id);
        return LiveResponseBuilder.BuildSummary(context);
    }

    public async Task<LiveScoreResponse> StartInnings(int id, StartLiveInningsRequest model)
    {
        var context = await _contextLoader.Load(id);

        // A repeat of the request that started this innings.
        if (context.Innings.LastOrDefault() is { IsComplete: false } latest
            && context.DeliveriesByInnings[latest.InningsId].Count == 0
            && latest.OpeningStrikerPlayerId == model.StrikerId
            && latest.OpeningNonStrikerPlayerId == model.NonStrikerId)
        {
            return LiveResponseBuilder.BuildLive(context);
        }

        EnsureInPlay(context.Match, "starting an innings");

        if (context.Match.Status is not (MatchStatus.ReadyToStart or MatchStatus.InningsBreak or MatchStatus.Live))
            throw new AppException("match must be ready before live scoring can start");

        if (context.Innings.Count >= 2)
            throw new AppException("all innings for this match have already been created");

        if (context.Innings.Any(innings => !innings.IsComplete))
            throw new AppException("complete the current innings before starting another");

        var inningsNumber = context.Innings.Count + 1;
        var battingTeamId = inningsNumber == 1
            ? context.ResolveFirstBattingTeamId()
            : context.Innings[0].BowlingTeamId;
        var bowlingTeamId = battingTeamId == context.Match.HomeTeamId
            ? context.Match.AwayTeamId!.Value
            : context.Match.HomeTeamId!.Value;
        var battingSelections = context.GetPlayingXi(battingTeamId);

        if (!model.StrikerId.HasValue || !model.NonStrikerId.HasValue)
            throw new AppException("select both opening batters");

        if (model.StrikerId == model.NonStrikerId)
            throw new AppException("opening batters must be different players");

        var battingOrder = battingSelections.Select(selection => selection.PlayerId).ToList();
        DeliveryRules.EnsureInLineup(model.StrikerId.Value, battingOrder, "striker");
        DeliveryRules.EnsureInLineup(model.NonStrikerId.Value, battingOrder, "non-striker");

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

        await _matchRepository.UpdateStatus(id, MatchStatus.Live, null);

        return await GetLive(id);
    }

    public async Task<LiveScoreResponse> RecordDelivery(int id, RecordDeliveryRequest model)
    {
        var context = await _contextLoader.Load(id);

        // Checked first, because the delivery may have ended the innings or the match.
        if (model.RequestId.HasValue
            && context.DeliveriesByInnings.Values.Any(deliveries => deliveries.Any(delivery => delivery.RequestId == model.RequestId)))
        {
            return LiveResponseBuilder.BuildLive(context);
        }

        if (model.AfterDeliveryId.HasValue && model.AfterDeliveryId != (context.LastDeliveryId ?? 0))
            throw new ConflictException("the score has changed since; check it and try again");

        EnsureInPlay(context.Match, "recording deliveries");

        var currentInnings = context.Innings.LastOrDefault(innings => !innings.IsComplete);

        if (currentInnings == null)
            throw new AppException("start an innings before recording scoring events");

        var delivery = DeliveryRules.Create(context, currentInnings, model);

        // Already saved by a request that did not wait for the lock, as from the version a deploy is replacing.
        if (await _matchRepository.AddDelivery(delivery) == null)
            return await GetLive(id);

        var updatedDeliveries = (await _matchRepository.GetDeliveries(currentInnings.InningsId)).ToList();
        // The delivery just added already says who faced it.
        var updatedComputation = context.Compute(currentInnings, updatedDeliveries, model.NextStrikerId);

        await _matchRepository.UpdateInnings(updatedComputation.UpdatedInnings);
        await _matchStatusService.UpdateMatchStatusAfterScoring(context.Match, context.Innings, updatedComputation.State);

        return await GetLive(id);
    }

    public async Task<LiveScoreResponse> UndoLastDelivery(int id, UndoRequest? model)
    {
        var context = await _contextLoader.Load(id);
        EnsureNotPaused(context.Match, "undoing a delivery");

        var latestInnings = context.Innings.LastOrDefault();

        if (latestInnings == null)
            throw new AppException("there is no live scoring data to undo");

        if (context.WasEndedEarly)
        {
            if (model?.DeliveryId != null && !model.Reopen)
                throw new AppException("the match has been ended early since; check the score and try again");

            // Ending the match was the last thing done, so that is undone and every delivery stays.
            await _matchRepository.UpdateStatus(id, _matchStatusService.DetermineStatusInPlay(context.Innings), null);
            return await GetLive(id);
        }

        // A repeat of the request that reopened the match.
        if (model?.Reopen == true)
            return LiveResponseBuilder.BuildLive(context);

        var deliveries = context.DeliveriesByInnings[latestInnings.InningsId];
        var lastDelivery = deliveries.LastOrDefault();

        if (model?.DeliveryId is { } deliveryId && deliveryId != lastDelivery?.BallId)
        {
            if (context.DeliveriesByInnings.Values.Any(recorded => recorded.Any(delivery => delivery.BallId == deliveryId)))
                throw new AppException("the match has moved on since; check the score and try again");

            // A repeat of the request that removed it.
            return LiveResponseBuilder.BuildLive(context);
        }

        if (lastDelivery == null)
            throw new AppException("there is no recorded delivery to undo");

        if (!await _matchRepository.DeleteDelivery(lastDelivery.BallId))
            return await GetLive(id);

        var updatedDeliveries = (await _matchRepository.GetDeliveries(latestInnings.InningsId)).ToList();
        // Whoever faced the removed delivery is back on strike.
        var updatedComputation = context.Compute(latestInnings, updatedDeliveries, deliveries[^1].BatsmanId);

        await _matchRepository.UpdateInnings(updatedComputation.UpdatedInnings);
        await _matchStatusService.UpdateMatchStatusAfterUndo(context.Match, context.Innings, updatedComputation.State);

        return await GetLive(id);
    }

    public async Task<LiveScoreResponse> UpdateStriker(int id, UpdateStrikerRequest model)
    {
        var context = await _contextLoader.Load(id);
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
        var context = await _contextLoader.Load(id);
        var match = context.Match;

        var action = (model.Action ?? string.Empty).Trim();
        var reason = (model.Reason ?? string.Empty).Trim();

        if (reason.Length == 0 && !action.Equals("resume", StringComparison.OrdinalIgnoreCase))
            throw new AppException("enter a reason before updating match control");

        if (action.Equals("pause", StringComparison.OrdinalIgnoreCase))
        {
            if (string.Equals(match.Status, MatchStatus.Completed, StringComparison.OrdinalIgnoreCase))
                throw new AppException("completed matches cannot be paused");

            if (string.Equals(match.Status, MatchStatus.Paused, StringComparison.OrdinalIgnoreCase))
                throw new AppException("the match is already paused; use resume to continue");

            if (match.Status is not (MatchStatus.Live or MatchStatus.InningsBreak) || context.Innings.Count == 0)
                throw new AppException("only matches in progress can be paused");

            await _matchRepository.UpdateStatus(id, MatchStatus.Paused, null, reason);
            return await GetLive(id);
        }

        if (action.Equals("resume", StringComparison.OrdinalIgnoreCase))
        {
            if (!string.Equals(match.Status, MatchStatus.Paused, StringComparison.OrdinalIgnoreCase))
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
            if (match.Status == MatchStatus.Completed)
                throw new AppException("the match has already finished");

            if (match.Status == MatchStatus.Draft)
                throw new AppException("complete the match setup before ending the match");

            await _matchRepository.UpdateStatus(id, MatchStatus.Completed, $"Ended early: {reason}");
            return await GetLive(id);
        }

        throw new AppException("unsupported match control action");
    }

    private static void EnsureInPlay(Match match, string action)
    {
        EnsureNotPaused(match, action);

        if (match.Status == MatchStatus.Completed)
            throw new AppException("the match has finished; undo to reopen it before {0}", action);
    }

    private static void EnsureNotPaused(Match match, string action)
    {
        if (match.Status == MatchStatus.Paused)
            throw new AppException("the match is paused; resume the game before {0}", action);
    }
}
