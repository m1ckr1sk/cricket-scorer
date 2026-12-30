using WebApi.Entities;

namespace WebApi.Helpers;

/// <summary>Everything recorded about a match that scoring depends on.</summary>
internal sealed record LiveContext(
    Match Match,
    List<MatchTeamSelection> Selections,
    List<MatchInnings> Innings,
    Dictionary<int, List<BallDelivery>> DeliveriesByInnings,
    Dictionary<int, Team> TeamsById,
    Dictionary<int, Player> PlayersById)
{
    public int? LastDeliveryId
        => Innings.Count == 0 ? null : DeliveriesByInnings[Innings[^1].InningsId].LastOrDefault()?.BallId;

    public bool WasEndedEarly
        => Match.Status == MatchStatus.Completed
            && Innings.Count > 0
            && !(Innings.Count == 2 && Innings[1].IsComplete);

    public List<MatchTeamSelection> GetPlayingXi(int teamId)
        => Selections.Where(selection => selection.TeamId == teamId && selection.IsPlayingXi).ToList();

    public int ResolveFirstBattingTeamId()
    {
        if (!Match.TossWinnerTeamId.HasValue || string.IsNullOrWhiteSpace(Match.TossDecision))
            throw new AppException("complete the toss details before starting live scoring");

        if (string.Equals(Match.TossDecision, "Bat", StringComparison.OrdinalIgnoreCase))
            return Match.TossWinnerTeamId.Value;

        return Match.TossWinnerTeamId == Match.HomeTeamId
            ? Match.AwayTeamId!.Value
            : Match.HomeTeamId!.Value;
    }

    /// <summary>The innings as it stands after these deliveries.</summary>
    /// <param name="chosenStrikerId">Who the scorer has put on strike since the last of them.</param>
    public LiveScoringEngine.Computation Compute(MatchInnings innings, IReadOnlyList<BallDelivery> deliveries, int? chosenStrikerId)
    {
        var rules = Match.MatchRules;

        return LiveScoringEngine.Compute(
            innings,
            deliveries,
            GetPlayingXi(innings.BattingTeamId),
            PlayersById,
            TeamsById[innings.BattingTeamId].Name ?? string.Empty,
            TeamsById[innings.BowlingTeamId].Name ?? string.Empty,
            Match.OversPerInnings ?? 20,
            rules.BallsPerOver,
            rules.WideRunsValue,
            rules.NoBallRunsValue,
            rules.PlayersPerSide,
            rules.LastManStanding,
            targetRuns: innings.InningsNumber == 2 ? Innings[0].Runs + 1 : null,
            chosenStrikerId);
    }
}
