namespace WebApi.Services;

using WebApi.Entities;
using WebApi.Helpers;
using WebApi.Models.Matches;
using WebApi.Repositories;

public interface IMatchSetupService
{
    Task<SetupResponse> GetSetup(int id);
    Task<SetupResponse> CreateSetup(SetupRequest model);
    Task<SetupResponse> UpdateSetup(int id, SetupRequest model);
}

public class MatchSetupService : IMatchSetupService
{
    private readonly IMatchRepository _matchRepository;
    private readonly ITeamRepository _teamRepository;
    private readonly IPlayerRepository _playerRepository;
    private readonly IMatchStatusService _matchStatusService;
    private readonly ICricsheetService _cricsheetService;

    public MatchSetupService(
        IMatchRepository matchRepository,
        ITeamRepository teamRepository,
        IPlayerRepository playerRepository,
        IMatchStatusService matchStatusService,
        ICricsheetService cricsheetService)
    {
        _matchRepository = matchRepository;
        _teamRepository = teamRepository;
        _playerRepository = playerRepository;
        _matchStatusService = matchStatusService;
        _cricsheetService = cricsheetService;
    }

    public async Task<SetupResponse> GetSetup(int id)
    {
        var match = await GetMatchById(id);
        var selections = await _matchRepository.GetSelections(id);

        return BuildSetupResponse(
            match,
            selections.Where(selection => selection.TeamId == match.HomeTeamId),
            selections.Where(selection => selection.TeamId == match.AwayTeamId),
            LockedSetup.AppliesTo(match, (await _matchRepository.GetInnings(id)).Any()));
    }

    public async Task<SetupResponse> CreateSetup(SetupRequest model)
    {
        await EnsureSetupReferencesExist(model);

        var match = new Match();
        model.ApplyTo(match);
        match.MatchRules = MatchRulesSettings.FromSetupRequest(model);
        var selections = BuildSelections(model);

        match.Status = _matchStatusService.DetermineStatus(match, selections);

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

        var isScoredHere = (await _matchRepository.GetInnings(id)).Any();
        if (LockedSetup.AppliesTo(match, isScoredHere))
        {
            await UpdateDetails(match, model, isScoredHere);
            return await GetSetup(id);
        }

        await EnsureSetupReferencesExist(model);

        model.ApplyTo(match);
        match.MatchRules = MatchRulesSettings.FromSetupRequest(model);

        var selections = BuildSelections(model);
        match.Status = _matchStatusService.DetermineStatus(match, selections);

        await _matchRepository.Update(match);
        await _matchRepository.ReplaceSelections(id, selections.Select(selection =>
        {
            selection.MatchId = id;
            return selection;
        }));

        return await GetSetup(id);
    }

    /// <summary>Updates what is left to change once scoring has started, and keeps the status and result.</summary>
    private async Task UpdateDetails(Match match, SetupRequest model, bool isScoredHere)
    {
        var locked = LockedSetup.From(match);
        var (matchType, oversPerInnings) = (match.MatchType, match.OversPerInnings);

        model.ApplyTo(match);
        match.MatchRules = MatchRulesSettings.FromSetupRequest(model);

        // Imported matches can lack these, but a setup request always has them.
        match.MatchType = matchType == null ? null : match.MatchType;
        match.OversPerInnings = oversPerInnings == null ? null : match.OversPerInnings;
        locked.EnsureUnchanged(match);

        var players = PlayingXi(await _matchRepository.GetSelections(match.MatchId));
        if (!players.SetEquals(PlayingXi(BuildSelections(model))))
            throw new AppException("scoring has started, so the players can no longer be changed");

        if (isScoredHere)
            match.CricsheetJson = _cricsheetService.SyncDetails(match.CricsheetJson, match);

        await _matchRepository.Update(match);
    }

    private static HashSet<(int, int, bool, bool)> PlayingXi(IEnumerable<MatchTeamSelection> selections)
        => selections
            .Where(selection => selection.IsPlayingXi)
            .Select(selection => (selection.TeamId, selection.PlayerId, selection.IsCaptain, selection.IsWicketKeeper))
            .ToHashSet();

    private async Task<Match> GetMatchById(int id)
    {
        var match = await _matchRepository.GetById(id);

        if (match == null)
            throw new KeyNotFoundException("match not found");

        return match;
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
        IEnumerable<MatchTeamSelection> awaySelections,
        bool isLocked)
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
            CanStart = validationErrors.Count == 0 && !isLocked,
            IsLocked = isLocked,
            ValidationErrors = validationErrors
        };
    }

    private static List<string> BuildValidationErrors(
        Match match,
        List<SetupSelectionResponse> homeSelections,
        List<SetupSelectionResponse> awaySelections)
    {
        var validationErrors = new List<string>();
        var rules = match.MatchRules;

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

        AddSelectionValidationErrors("Home", homeSelections, validationErrors, rules.PlayersPerSide);
        AddSelectionValidationErrors("Away", awaySelections, validationErrors, rules.PlayersPerSide);

        if (!match.TossWinnerTeamId.HasValue)
            validationErrors.Add("A toss winner must be selected before the match can start.");

        if (string.IsNullOrWhiteSpace(match.TossDecision))
            validationErrors.Add("A toss decision must be selected before the match can start.");

        return validationErrors;
    }

    private static void AddSelectionValidationErrors(
        string label,
        List<SetupSelectionResponse> selections,
        List<string> validationErrors,
        int playersPerSide)
    {
        var playingXi = selections.Where(selection => selection.IsPlayingXi).ToList();

        if (playingXi.Count != playersPerSide)
            validationErrors.Add($"{label} playing XI must contain exactly {playersPerSide} players.");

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
