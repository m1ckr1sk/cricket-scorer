namespace WebApi.Services;

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using AutoMapper;
using WebApi.Entities;
using WebApi.Helpers;
using WebApi.Models.Matches;
using WebApi.Repositories;

public interface IMatchService
{
    Task<IEnumerable<Match>> GetAll();
    Task<Match> GetById(int id);
    Task<int> Create(CreateRequest model);
    Task Update(int id, UpdateRequest model);
    Task<SetupResponse> GetSetup(int id);
    Task<SetupResponse> CreateSetup(SetupRequest model);
    Task<SetupResponse> UpdateSetup(int id, SetupRequest model);
    Task<CricsheetMatchDocument> GetCricsheet(int id);
    Task<int> CreateCricsheet(CricsheetMatchDocument model);
    Task<CricsheetMatchDocument> UpdateCricsheet(int id, CricsheetMatchDocument model);
    Task<LiveScoreResponse> GetLive(int id);
    Task<MatchSummaryResponse> GetSummary(int id);
    Task<LiveScoreResponse> StartInnings(int id, StartLiveInningsRequest model);
    Task<LiveScoreResponse> RecordDelivery(int id, RecordDeliveryRequest model);
    Task<LiveScoreResponse> UndoLastDelivery(int id);
    Task Delete(int id);
    Task DeleteAll();
}

public class MatchService : IMatchService
{
    private static readonly JsonSerializerOptions _cricsheetSerializerOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly IMatchRepository _matchRepository;
    private readonly ITeamRepository _teamRepository;
    private readonly IPlayerRepository _playerRepository;
    private readonly IMapper _mapper;

    public MatchService(
        IMatchRepository matchRepository,
        ITeamRepository teamRepository,
        IPlayerRepository playerRepository,
        IMapper mapper)
    {
        _matchRepository = matchRepository;
        _teamRepository = teamRepository;
        _playerRepository = playerRepository;
        _mapper = mapper;
    }

    public async Task<IEnumerable<Match>> GetAll()
    {
        return await _matchRepository.GetAll();
    }

    public async Task<Match> GetById(int id)
    {
        var match = await _matchRepository.GetById(id);

        if (match == null)
            throw new KeyNotFoundException("match not found");

        return match;
    }

    public async Task<int> Create(CreateRequest model)
    {
        var match = _mapper.Map<Match>(model);
        match.Status ??= "Draft";

        return await _matchRepository.Create(match);
    }

    public async Task Update(int id, UpdateRequest model)
    {
        var match = await _matchRepository.GetById(id);

        if (match == null)
            throw new KeyNotFoundException("match not found");

        _mapper.Map(model, match);

        await _matchRepository.Update(match);
    }

    public async Task<SetupResponse> GetSetup(int id)
    {
        var match = await GetById(id);
        var selections = await _matchRepository.GetSelections(id);

        return BuildSetupResponse(
            match,
            selections.Where(selection => selection.TeamId == match.HomeTeamId),
            selections.Where(selection => selection.TeamId == match.AwayTeamId));
    }

    public async Task<SetupResponse> CreateSetup(SetupRequest model)
    {
        await EnsureSetupReferencesExist(model);

        var match = _mapper.Map<Match>(model);
        var selections = BuildSelections(model);

        match.Status = DetermineStatus(match, selections);

        var matchId = await _matchRepository.Create(match);

        await _matchRepository.ReplaceSelections(matchId, selections.Select(selection =>
        {
            selection.MatchId = matchId;
            return selection;
        }));

        return await GetSetup(matchId);
    }

    public async Task<SetupResponse> UpdateSetup(int id, SetupRequest model)
    {
        var match = await _matchRepository.GetById(id);

        if (match == null)
            throw new KeyNotFoundException("match not found");

        await EnsureSetupReferencesExist(model);

        _mapper.Map(model, match);

        var selections = BuildSelections(model);
        match.Status = DetermineStatus(match, selections);

        await _matchRepository.Update(match);
        await _matchRepository.ReplaceSelections(id, selections.Select(selection =>
        {
            selection.MatchId = id;
            return selection;
        }));

        return await GetSetup(id);
    }

    public async Task<CricsheetMatchDocument> GetCricsheet(int id)
    {
        var match = await GetById(id);

        if (string.IsNullOrWhiteSpace(match.CricsheetJson))
            throw new KeyNotFoundException("cricsheet schema not found for match");

        var document = JsonSerializer.Deserialize<CricsheetMatchDocument>(match.CricsheetJson, _cricsheetSerializerOptions);

        if (document == null)
            throw new AppException("stored cricsheet schema is invalid");

        return document;
    }

    public async Task<int> CreateCricsheet(CricsheetMatchDocument model)
    {
        ValidateCricsheet(model);

        var match = BuildCricsheetSummary(model);
        match.CricsheetJson = SerializeCricsheet(model);

        return await _matchRepository.Create(match);
    }

    public async Task<CricsheetMatchDocument> UpdateCricsheet(int id, CricsheetMatchDocument model)
    {
        var existingMatch = await _matchRepository.GetById(id);

        if (existingMatch == null)
            throw new KeyNotFoundException("match not found");

        ValidateCricsheet(model);

        var summary = BuildCricsheetSummary(model);
        summary.MatchId = id;
        summary.HomeTeamId = existingMatch.HomeTeamId;
        summary.AwayTeamId = existingMatch.AwayTeamId;
        summary.TossWinnerTeamId = existingMatch.TossWinnerTeamId;
        summary.TossDecision = existingMatch.TossDecision;
        summary.CricsheetJson = SerializeCricsheet(model);

        await _matchRepository.Update(summary);

        return model;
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
        var cricsheetJson = SyncCricsheetDocumentForInnings(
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
        await UpdateMatchStatusAfterScoring(context.Match, context.Innings, updatedComputation);

        var updatedMatch = await _matchRepository.GetById(id);
        if (updatedMatch != null && !string.IsNullOrWhiteSpace(updatedMatch.CricsheetJson))
        {
            var doc = JsonSerializer.Deserialize<CricsheetMatchDocument>(updatedMatch.CricsheetJson, _cricsheetSerializerOptions);
            if (doc != null)
            {
                AppendDeliveryToCricsheet(doc, currentInnings.InningsNumber, delivery, nonStrikerId, context.PlayersById);
                if (updatedComputation.State.IsComplete && updatedComputation.State.InningsNumber == 2)
                    UpdateCricsheetOutcome(doc, updatedComputation.State, context.Innings[0].Runs);
                await _matchRepository.UpdateCricsheetJson(id, SerializeCricsheet(doc));
            }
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
        await UpdateMatchStatusAfterUndo(context.Match, context.Innings, updatedComputation);

        if (!string.IsNullOrWhiteSpace(context.Match.CricsheetJson))
        {
            var doc = JsonSerializer.Deserialize<CricsheetMatchDocument>(context.Match.CricsheetJson, _cricsheetSerializerOptions);
            if (doc != null)
            {
                RemoveLastDeliveryFromCricsheet(doc, latestInnings.InningsNumber);
                await _matchRepository.UpdateCricsheetJson(id, SerializeCricsheet(doc));
            }
        }

        return await GetLive(id);
    }

    public async Task Delete(int id)
    {
        await _matchRepository.Delete(id);
    }

    public async Task DeleteAll()
    {
        await _matchRepository.DeleteAll();
    }

    private static void ValidateCricsheet(CricsheetMatchDocument model)
    {
        var validationErrors = CricsheetMatchValidator.Validate(model);

        if (validationErrors.Count != 0)
            throw new AppException("Cricsheet validation failed: {0}", string.Join(" | ", validationErrors));
    }

    private static string SerializeCricsheet(CricsheetMatchDocument model)
    {
        return JsonSerializer.Serialize(model, _cricsheetSerializerOptions);
    }

    private static string PlayerIdToGuid(int playerId)
    {
        return $"00000000-0000-0000-0000-{playerId:D12}";
    }

    private static string SyncCricsheetDocumentForInnings(
        string? existingJson,
        int inningsNumber,
        string battingTeamName,
        Match match,
        IReadOnlyList<MatchTeamSelection> selections,
        IReadOnlyDictionary<int, Team> teamsById,
        IReadOnlyDictionary<int, Player> playersById)
    {
        CricsheetMatchDocument doc;

        if (inningsNumber == 1 || string.IsNullOrWhiteSpace(existingJson))
        {
            doc = BuildInitialCricsheetDocument(match, selections, teamsById, playersById);
        }
        else
        {
            doc = JsonSerializer.Deserialize<CricsheetMatchDocument>(existingJson, _cricsheetSerializerOptions)
                  ?? BuildInitialCricsheetDocument(match, selections, teamsById, playersById);
        }

        while (doc.Innings.Count < inningsNumber - 1)
            doc.Innings.Add(new CricsheetInnings());

        if (doc.Innings.Count < inningsNumber)
            doc.Innings.Add(new CricsheetInnings { Team = battingTeamName });
        else
            doc.Innings[inningsNumber - 1] = new CricsheetInnings { Team = battingTeamName };

        return SerializeCricsheet(doc);
    }

    private static CricsheetMatchDocument BuildInitialCricsheetDocument(
        Match match,
        IReadOnlyList<MatchTeamSelection> selections,
        IReadOnlyDictionary<int, Team> teamsById,
        IReadOnlyDictionary<int, Player> playersById)
    {
        var homeTeamName = match.HomeTeamId.HasValue && teamsById.TryGetValue(match.HomeTeamId.Value, out var homeTeam)
            ? homeTeam.Name ?? string.Empty
            : string.Empty;
        var awayTeamName = match.AwayTeamId.HasValue && teamsById.TryGetValue(match.AwayTeamId.Value, out var awayTeam)
            ? awayTeam.Name ?? string.Empty
            : string.Empty;

        var homeSelections = selections.Where(s => match.HomeTeamId.HasValue && s.TeamId == match.HomeTeamId.Value).ToList();
        var awaySelections = selections.Where(s => match.AwayTeamId.HasValue && s.TeamId == match.AwayTeamId.Value).ToList();

        var registry = new Dictionary<string, string>();
        var homePlayers = new List<string>();
        var awayPlayers = new List<string>();

        foreach (var selection in homeSelections)
        {
            var name = playersById.TryGetValue(selection.PlayerId, out var p) ? p.Name ?? $"Player {selection.PlayerId}" : $"Player {selection.PlayerId}";
            homePlayers.Add(name);
            registry[name] = PlayerIdToGuid(selection.PlayerId);
        }

        foreach (var selection in awaySelections)
        {
            var name = playersById.TryGetValue(selection.PlayerId, out var p) ? p.Name ?? $"Player {selection.PlayerId}" : $"Player {selection.PlayerId}";
            awayPlayers.Add(name);
            registry[name] = PlayerIdToGuid(selection.PlayerId);
        }

        var tossWinnerName = match.TossWinnerTeamId.HasValue && teamsById.TryGetValue(match.TossWinnerTeamId.Value, out var tossTeam)
            ? tossTeam.Name ?? string.Empty
            : string.Empty;

        return new CricsheetMatchDocument
        {
            Meta = new CricsheetMeta
            {
                DataVersion = "1.1.0",
                Created = DateTime.UtcNow.ToString("yyyy-MM-dd"),
                Revision = 1
            },
            Info = new CricsheetInfo
            {
                BallsPerOver = 6,
                Dates = match.Date.HasValue ? [match.Date.Value.ToString("yyyy-MM-dd")] : [],
                Venue = match.Venue,
                Teams = [homeTeamName, awayTeamName],
                MatchType = match.MatchType,
                Overs = match.OversPerInnings,
                Toss = new CricsheetToss
                {
                    Winner = tossWinnerName,
                    Decision = match.TossDecision
                },
                Players = new Dictionary<string, List<string>>
                {
                    [homeTeamName] = homePlayers,
                    [awayTeamName] = awayPlayers
                },
                Registry = new CricsheetRegistry { People = registry }
            },
            Innings = []
        };
    }

    private static void AppendDeliveryToCricsheet(
        CricsheetMatchDocument doc,
        int inningsNumber,
        BallDelivery delivery,
        int? nonStrikerId,
        IReadOnlyDictionary<int, Player> playersById)
    {
        var inningsIndex = inningsNumber - 1;
        if (inningsIndex < 0 || inningsIndex >= doc.Innings.Count)
            return;

        var innings = doc.Innings[inningsIndex];
        var cricsheetOverNumber = delivery.OverNumber - 1;

        var over = innings.Overs.FirstOrDefault(o => o.OverNumber == cricsheetOverNumber);
        if (over == null)
        {
            over = new CricsheetOver { OverNumber = cricsheetOverNumber };
            innings.Overs.Add(over);
        }

        var batterName = playersById.TryGetValue(delivery.BatsmanId, out var batter)
            ? batter.Name ?? $"Player {delivery.BatsmanId}"
            : $"Player {delivery.BatsmanId}";

        var bowlerName = playersById.TryGetValue(delivery.BowlerId, out var bowler)
            ? bowler.Name ?? $"Player {delivery.BowlerId}"
            : $"Player {delivery.BowlerId}";

        var nonStrikerName = nonStrikerId.HasValue && playersById.TryGetValue(nonStrikerId.Value, out var nonStriker)
            ? nonStriker.Name ?? $"Player {nonStrikerId.Value}"
            : string.Empty;

        CricsheetExtras? extras = null;
        if (!string.IsNullOrWhiteSpace(delivery.Extras))
        {
            extras = delivery.Extras switch
            {
                "Wide" => new CricsheetExtras { Wides = delivery.ExtraRuns },
                "NoBall" => new CricsheetExtras { NoBalls = delivery.ExtraRuns },
                "Bye" => new CricsheetExtras { Byes = delivery.ExtraRuns },
                "LegBye" => new CricsheetExtras { LegByes = delivery.ExtraRuns },
                _ => null
            };
        }

        var wickets = new List<CricsheetWicket>();
        if (delivery.DismissedBatsmanId.HasValue && !string.IsNullOrWhiteSpace(delivery.DismissalType))
        {
            var playerOutName = playersById.TryGetValue(delivery.DismissedBatsmanId.Value, out var dismissed)
                ? dismissed.Name ?? $"Player {delivery.DismissedBatsmanId.Value}"
                : $"Player {delivery.DismissedBatsmanId.Value}";

            var fielders = new List<CricsheetWicketFielder>();
            if (delivery.FielderId.HasValue && playersById.TryGetValue(delivery.FielderId.Value, out var fielder))
                fielders.Add(new CricsheetWicketFielder { Name = fielder.Name ?? $"Player {delivery.FielderId.Value}" });

            wickets.Add(new CricsheetWicket
            {
                Kind = delivery.DismissalType,
                PlayerOut = playerOutName,
                Fielders = fielders
            });
        }

        over.Deliveries.Add(new CricsheetDelivery
        {
            Batter = batterName,
            Bowler = bowlerName,
            NonStriker = nonStrikerName,
            Runs = new CricsheetRuns
            {
                Batter = delivery.RunsScored,
                Extras = delivery.ExtraRuns,
                Total = delivery.RunsScored + delivery.ExtraRuns
            },
            Extras = extras,
            Wickets = wickets
        });
    }

    private static void RemoveLastDeliveryFromCricsheet(CricsheetMatchDocument doc, int inningsNumber)
    {
        var inningsIndex = inningsNumber - 1;
        if (inningsIndex < 0 || inningsIndex >= doc.Innings.Count)
            return;

        var innings = doc.Innings[inningsIndex];

        for (var i = innings.Overs.Count - 1; i >= 0; i--)
        {
            var over = innings.Overs[i];
            if (over.Deliveries.Count > 0)
            {
                over.Deliveries.RemoveAt(over.Deliveries.Count - 1);
                if (over.Deliveries.Count == 0)
                    innings.Overs.RemoveAt(i);
                return;
            }
        }
    }

    private static void UpdateCricsheetOutcome(CricsheetMatchDocument doc, LiveInningsState secondInnings, int firstInningsRuns)
    {
        if (doc.Info == null)
            return;

        if (secondInnings.Runs >= firstInningsRuns + 1)
        {
            doc.Info.Outcome = new CricsheetOutcome
            {
                Winner = secondInnings.BattingTeamName,
                By = new CricsheetOutcomeBy { Wickets = 10 - secondInnings.Wickets }
            };
        }
        else if (secondInnings.Runs == firstInningsRuns)
        {
            doc.Info.Outcome = new CricsheetOutcome { Result = "tie" };
        }
        else
        {
            doc.Info.Outcome = new CricsheetOutcome
            {
                Winner = secondInnings.BowlingTeamName,
                By = new CricsheetOutcomeBy { Runs = firstInningsRuns - secondInnings.Runs }
            };
        }
    }

    private static Match BuildCricsheetSummary(CricsheetMatchDocument document)
    {
        var teams = document.Info!.Teams;
        var eventName = document.Info.Event?.Name;
        var firstDate = ParseFirstDate(document.Info.Dates);

        return new Match
        {
            Name = string.IsNullOrWhiteSpace(eventName)
                ? $"{teams[0]} vs {teams[1]}"
                : $"{teams[0]} vs {teams[1]} - {eventName}",
            MatchType = document.Info.MatchType,
            OversPerInnings = document.Info.Overs,
            Venue = document.Info.Venue,
            Date = firstDate,
            StartTime = firstDate,
            TossDecision = document.Info.Toss?.Decision,
            Status = DetermineCricsheetStatus(document),
            Result = BuildResultSummary(document.Info.Outcome)
        };
    }

    private static DateTime? ParseFirstDate(IEnumerable<string> dates)
    {
        var first = dates.FirstOrDefault();

        if (string.IsNullOrWhiteSpace(first))
            return null;

        return DateTime.TryParseExact(
            first,
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var parsedDate)
            ? parsedDate
            : null;
    }

    private static string DetermineCricsheetStatus(CricsheetMatchDocument document)
    {
        if (document.Innings.Count > 0 && document.Info?.Outcome != null)
            return "Completed";

        return "Draft";
    }

    private static string? BuildResultSummary(CricsheetOutcome? outcome)
    {
        if (outcome == null)
            return null;

        if (!string.IsNullOrWhiteSpace(outcome.Winner))
        {
            if (outcome.By?.Innings == 1 && outcome.By.Runs.HasValue)
                return $"{outcome.Winner} won by an innings and {outcome.By.Runs.Value} runs";

            if (outcome.By?.Runs.HasValue == true)
                return $"{outcome.Winner} won by {outcome.By.Runs.Value} runs";

            if (outcome.By?.Wickets.HasValue == true)
                return $"{outcome.Winner} won by {outcome.By.Wickets.Value} wickets";

            return $"{outcome.Winner} won";
        }

        if (!string.IsNullOrWhiteSpace(outcome.Result) && !string.IsNullOrWhiteSpace(outcome.Eliminator))
            return $"{outcome.Result} - eliminator won by {outcome.Eliminator}";

        if (!string.IsNullOrWhiteSpace(outcome.Result) && !string.IsNullOrWhiteSpace(outcome.BowlOut))
            return $"{outcome.Result} - bowl-out won by {outcome.BowlOut}";

        return outcome.Result;
    }

    private async Task EnsureSetupReferencesExist(SetupRequest model)
    {
        if (model.HomeTeamId == model.AwayTeamId)
            throw new AppException("home and away teams must be different");

        var homeTeam = await _teamRepository.GetById(model.HomeTeamId!.Value);
        if (homeTeam == null)
            throw new AppException("home team not found");

        var awayTeam = await _teamRepository.GetById(model.AwayTeamId!.Value);
        if (awayTeam == null)
            throw new AppException("away team not found");

        if (model.TossWinnerTeamId.HasValue
            && model.TossWinnerTeamId != model.HomeTeamId
            && model.TossWinnerTeamId != model.AwayTeamId)
        {
            throw new AppException("toss winner must be either the home team or the away team");
        }

        var selectedPlayerIds = model.HomeTeamSelections
            .Concat(model.AwayTeamSelections)
            .Select(selection => selection.PlayerId!.Value)
            .ToList();

        if (selectedPlayerIds.Count != selectedPlayerIds.Distinct().Count())
            throw new AppException("a player can only be selected for one side in a match");

        foreach (var playerId in selectedPlayerIds.Distinct())
        {
            var player = await _playerRepository.GetById(playerId);

            if (player == null)
                throw new AppException("player {0} not found", playerId);

            var belongsToHomeSelection = model.HomeTeamSelections.Any(selection => selection.PlayerId == playerId);
            var expectedClubId = belongsToHomeSelection ? homeTeam.ClubId : awayTeam.ClubId;
            var sideLabel = belongsToHomeSelection ? "home" : "away";

            if (player.ClubId != expectedClubId)
                throw new AppException("player {0} does not belong to the selected {1} team club", playerId, sideLabel);
        }
    }

    private static List<MatchTeamSelection> BuildSelections(SetupRequest model)
    {
        var selections = new List<MatchTeamSelection>();

        selections.AddRange(model.HomeTeamSelections.Select(selection => new MatchTeamSelection
        {
            TeamId = model.HomeTeamId!.Value,
            PlayerId = selection.PlayerId!.Value,
            IsPlayingXi = selection.IsPlayingXi,
            IsCaptain = selection.IsCaptain,
            IsWicketKeeper = selection.IsWicketKeeper
        }));

        selections.AddRange(model.AwayTeamSelections.Select(selection => new MatchTeamSelection
        {
            TeamId = model.AwayTeamId!.Value,
            PlayerId = selection.PlayerId!.Value,
            IsPlayingXi = selection.IsPlayingXi,
            IsCaptain = selection.IsCaptain,
            IsWicketKeeper = selection.IsWicketKeeper
        }));

        return selections;
    }

    private SetupResponse BuildSetupResponse(
        Match match,
        IEnumerable<MatchTeamSelection> homeSelections,
        IEnumerable<MatchTeamSelection> awaySelections)
    {
        var homeSelectionList = homeSelections
            .Select(ToSelectionResponse)
            .ToList();
        var awaySelectionList = awaySelections
            .Select(ToSelectionResponse)
            .ToList();

        var validationErrors = BuildValidationErrors(match, homeSelectionList, awaySelectionList);

        return new SetupResponse
        {
            Match = match,
            HomeTeamSelections = homeSelectionList,
            AwayTeamSelections = awaySelectionList,
            CanStart = validationErrors.Count == 0,
            ValidationErrors = validationErrors
        };
    }

    private string DetermineStatus(Match match, IEnumerable<MatchTeamSelection> selections)
    {
        var homeSelections = selections
            .Where(selection => selection.TeamId == match.HomeTeamId)
            .Select(ToSelectionResponse)
            .ToList();
        var awaySelections = selections
            .Where(selection => selection.TeamId == match.AwayTeamId)
            .Select(ToSelectionResponse)
            .ToList();

        var hasCoreConfiguration = HasCoreConfiguration(match);
        var hasReadySquads = HasReadySquad(homeSelections) && HasReadySquad(awaySelections);
        var hasTossDetails = match.TossWinnerTeamId.HasValue && !string.IsNullOrWhiteSpace(match.TossDecision);

        if (hasCoreConfiguration && hasReadySquads && hasTossDetails)
            return "ReadyToStart";

        if (hasCoreConfiguration && hasReadySquads)
            return "TeamsReady";

        return "Draft";
    }

    private static bool HasCoreConfiguration(Match match)
    {
        return !string.IsNullOrWhiteSpace(match.Name)
            && !string.IsNullOrWhiteSpace(match.MatchType)
            && match.OversPerInnings.HasValue
            && match.OversPerInnings.Value > 0
            && !string.IsNullOrWhiteSpace(match.Venue)
            && match.Date.HasValue
            && match.StartTime.HasValue
            && match.HomeTeamId.HasValue
            && match.AwayTeamId.HasValue;
    }

    private static bool HasReadySquad(IEnumerable<SetupSelectionResponse> selections)
    {
        var playingXi = selections.Where(selection => selection.IsPlayingXi).ToList();

        return playingXi.Count == 11
            && playingXi.Count(selection => selection.IsCaptain) == 1
            && playingXi.Count(selection => selection.IsWicketKeeper) == 1;
    }

    private static List<string> BuildValidationErrors(
        Match match,
        List<SetupSelectionResponse> homeSelections,
        List<SetupSelectionResponse> awaySelections)
    {
        var validationErrors = new List<string>();

        if (string.IsNullOrWhiteSpace(match.Name))
            validationErrors.Add("Match name is required.");

        if (string.IsNullOrWhiteSpace(match.MatchType))
            validationErrors.Add("Match type is required.");

        if (!match.OversPerInnings.HasValue || match.OversPerInnings.Value <= 0)
            validationErrors.Add("Overs per innings must be greater than zero.");

        if (string.IsNullOrWhiteSpace(match.Venue))
            validationErrors.Add("Venue is required.");

        if (!match.Date.HasValue)
            validationErrors.Add("Match date is required.");

        if (!match.StartTime.HasValue)
            validationErrors.Add("Start time is required.");

        if (!match.HomeTeamId.HasValue)
            validationErrors.Add("A home team must be selected.");

        if (!match.AwayTeamId.HasValue)
            validationErrors.Add("An away team must be selected.");

        if (match.HomeTeamId.HasValue && match.AwayTeamId.HasValue && match.HomeTeamId == match.AwayTeamId)
            validationErrors.Add("Home and away teams must be different.");

        AddSelectionValidationErrors("Home", homeSelections, validationErrors);
        AddSelectionValidationErrors("Away", awaySelections, validationErrors);

        if (!match.TossWinnerTeamId.HasValue)
            validationErrors.Add("A toss winner must be selected before the match can start.");

        if (string.IsNullOrWhiteSpace(match.TossDecision))
            validationErrors.Add("A toss decision must be selected before the match can start.");

        return validationErrors;
    }

    private static void AddSelectionValidationErrors(
        string label,
        List<SetupSelectionResponse> selections,
        List<string> validationErrors)
    {
        var playingXi = selections.Where(selection => selection.IsPlayingXi).ToList();

        if (playingXi.Count != 11)
            validationErrors.Add($"{label} playing XI must contain exactly 11 players.");

        if (playingXi.Count(selection => selection.IsCaptain) != 1)
            validationErrors.Add($"{label} playing XI must have exactly one captain.");

        if (playingXi.Count(selection => selection.IsWicketKeeper) != 1)
            validationErrors.Add($"{label} playing XI must have exactly one wicket keeper.");
    }

    private static SetupSelectionResponse ToSelectionResponse(MatchTeamSelection selection)
    {
        return new SetupSelectionResponse
        {
            PlayerId = selection.PlayerId,
            PlayerName = selection.PlayerName,
            IsPlayingXi = selection.IsPlayingXi,
            IsCaptain = selection.IsCaptain,
            IsWicketKeeper = selection.IsWicketKeeper
        };
    }

    private async Task UpdateMatchStatusAfterScoring(Match match, List<MatchInnings> innings, LiveScoringEngine.Computation updatedInnings)
    {
        if (updatedInnings.State.IsComplete)
        {
            if (updatedInnings.State.InningsNumber == 2)
            {
                var firstInningsRuns = innings[0].Runs;
                var result = BuildLiveResult(updatedInnings.State, firstInningsRuns);
                await _matchRepository.UpdateStatus(match.MatchId, "Completed", result);
                return;
            }

            await _matchRepository.UpdateStatus(match.MatchId, "InningsBreak", null);
            return;
        }

        await _matchRepository.UpdateStatus(match.MatchId, "Live", null);
    }

    private async Task UpdateMatchStatusAfterUndo(Match match, List<MatchInnings> innings, LiveScoringEngine.Computation updatedInnings)
    {
        if (innings.Count >= 2 && updatedInnings.State.InningsNumber == 2 && updatedInnings.State.IsComplete)
        {
            var result = BuildLiveResult(updatedInnings.State, innings[0].Runs);
            await _matchRepository.UpdateStatus(match.MatchId, "Completed", result);
            return;
        }

        if (innings.Count == 1 && updatedInnings.State.IsComplete)
        {
            await _matchRepository.UpdateStatus(match.MatchId, "InningsBreak", null);
            return;
        }

        await _matchRepository.UpdateStatus(match.MatchId, "Live", null);
    }

    private static string BuildLiveResult(LiveInningsState secondInnings, int firstInningsRuns)
    {
        if (secondInnings.Runs >= firstInningsRuns + 1)
        {
            return $"{secondInnings.BattingTeamName} won by {10 - secondInnings.Wickets} wickets";
        }

        if (secondInnings.Runs == firstInningsRuns)
        {
            return "Match tied";
        }

        return $"{secondInnings.BowlingTeamName} won by {firstInningsRuns - secondInnings.Runs} runs";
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
        var match = await GetById(id);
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
