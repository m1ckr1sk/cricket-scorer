namespace WebApi.Services;

using AutoMapper;
using BCrypt.Net;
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
    Task Delete(int id);
    Task DeleteAll();
}

public class MatchService : IMatchService
{
    private IMatchRepository _matchRepository;
    private ITeamRepository _teamRepository;
    private IPlayerRepository _playerRepository;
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
        // map model to new match object
        var match = _mapper.Map<Match>(model);
        match.Status ??= "Draft";

        // save match
        return await _matchRepository.Create(match);
    }

    public async Task Update(int id, UpdateRequest model)
    {
        var match = await _matchRepository.GetById(id);

        if (match == null)
            throw new KeyNotFoundException("match not found");

        // copy model props to match
        _mapper.Map(model, match);

        // save match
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

    public async Task Delete(int id)
    {
        await _matchRepository.Delete(id);
    }

    public async Task DeleteAll()
    {
        await _matchRepository.DeleteAll();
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

        if (model.TossWinnerTeamId.HasValue &&
            model.TossWinnerTeamId != model.HomeTeamId &&
            model.TossWinnerTeamId != model.AwayTeamId)
            throw new AppException("toss winner must be either the home team or the away team");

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
