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
}
