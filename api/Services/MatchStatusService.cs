namespace WebApi.Services;

using WebApi.Entities;
using WebApi.Helpers;
using WebApi.Models.Matches;
using WebApi.Repositories;

public interface IMatchStatusService
{
    string DetermineStatus(Match match, IEnumerable<MatchTeamSelection> selections);
    /// <summary>The status of a match that has started and is neither paused nor finished.</summary>
    string DetermineStatusInPlay(IReadOnlyList<MatchInnings> innings);
    Task UpdateMatchStatusAfterScoring(Match match, List<MatchInnings> innings, LiveInningsState updatedState);
    Task UpdateMatchStatusAfterUndo(Match match, List<MatchInnings> innings, LiveInningsState updatedState);
}

public class MatchStatusService : IMatchStatusService
{
    private readonly IMatchRepository _matchRepository;

    public MatchStatusService(IMatchRepository matchRepository)
    {
        _matchRepository = matchRepository;
    }

    public string DetermineStatus(Match match, IEnumerable<MatchTeamSelection> selections)
    {
        var rules = match.MatchRules;
        var homeSelections = selections
            .Where(selection => selection.TeamId == match.HomeTeamId)
            .Select(ToSelectionResponse)
            .ToList();
        var awaySelections = selections
            .Where(selection => selection.TeamId == match.AwayTeamId)
            .Select(ToSelectionResponse)
            .ToList();

        var hasCoreConfiguration = HasCoreConfiguration(match);
        var hasReadySquads = HasReadySquad(homeSelections, rules.PlayersPerSide) && HasReadySquad(awaySelections, rules.PlayersPerSide);
        var hasTossDetails = match.TossWinnerTeamId.HasValue && !string.IsNullOrWhiteSpace(match.TossDecision);

        if (hasCoreConfiguration && hasReadySquads && hasTossDetails)
            return MatchStatus.ReadyToStart;

        if (hasCoreConfiguration && hasReadySquads)
            return MatchStatus.TeamsReady;

        return MatchStatus.Draft;
    }

    public string DetermineStatusInPlay(IReadOnlyList<MatchInnings> innings)
        => innings.Count == 1 && innings[0].IsComplete ? MatchStatus.InningsBreak : MatchStatus.Live;

    public async Task UpdateMatchStatusAfterScoring(Match match, List<MatchInnings> innings, LiveInningsState updatedState)
    {
        if (updatedState.IsComplete)
        {
            if (updatedState.InningsNumber == 2)
            {
                var firstInningsRuns = innings[0].Runs;
                var result = BuildLiveResult(updatedState, firstInningsRuns);
                await _matchRepository.UpdateStatus(match.MatchId, MatchStatus.Completed, result);
                return;
            }

            await _matchRepository.UpdateStatus(match.MatchId, MatchStatus.InningsBreak, null);
            return;
        }

        await _matchRepository.UpdateStatus(match.MatchId, MatchStatus.Live, null);
    }

    public async Task UpdateMatchStatusAfterUndo(Match match, List<MatchInnings> innings, LiveInningsState updatedState)
    {
        if (innings.Count >= 2 && updatedState.InningsNumber == 2 && updatedState.IsComplete)
        {
            var result = BuildLiveResult(updatedState, innings[0].Runs);
            await _matchRepository.UpdateStatus(match.MatchId, MatchStatus.Completed, result);
            return;
        }

        if (innings.Count == 1 && updatedState.IsComplete)
        {
            await _matchRepository.UpdateStatus(match.MatchId, MatchStatus.InningsBreak, null);
            return;
        }

        await _matchRepository.UpdateStatus(match.MatchId, MatchStatus.Live, null);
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

    private static bool HasReadySquad(IEnumerable<SetupSelectionResponse> selections, int playersPerSide)
    {
        var playingXi = selections.Where(selection => selection.IsPlayingXi).ToList();

        return playingXi.Count == playersPerSide
            && playingXi.Count(selection => selection.IsCaptain) == 1
            && playingXi.Count(selection => selection.IsWicketKeeper) == 1;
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

    private static string BuildLiveResult(LiveInningsState secondInnings, int firstInningsRuns)
    {
        if (secondInnings.Runs >= firstInningsRuns + 1)
        {
            return $"{secondInnings.BattingTeamName} won by {secondInnings.WicketsInHand} wickets";
        }

        if (secondInnings.Runs == firstInningsRuns)
        {
            return "Match tied";
        }

        return $"{secondInnings.BowlingTeamName} won by {firstInningsRuns - secondInnings.Runs} runs";
    }
}
