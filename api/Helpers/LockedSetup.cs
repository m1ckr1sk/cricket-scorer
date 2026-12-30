namespace WebApi.Helpers;

using WebApi.Entities;

/// <summary>
/// The parts of a match's setup that recorded deliveries depend on. They cannot change once scoring starts.
/// </summary>
public sealed record LockedSetup(
    int? HomeTeamId,
    int? AwayTeamId,
    int? TossWinnerTeamId,
    string? TossDecision,
    string? MatchType,
    int? OversPerInnings,
    string Rules)
{
    /// <summary>Imported matches have no innings of their own, but their status shows that they have started.</summary>
    public static bool AppliesTo(Match match, bool isScoredHere)
        => isScoredHere || match.Status is not (null or MatchStatus.Draft or MatchStatus.TeamsReady or MatchStatus.ReadyToStart);

    public static LockedSetup From(Match match)
    {
        // These only describe the conditions, so they stay editable. Blank values become the defaults.
        var rules = match.MatchRules;
        rules.BallType = rules.PitchCondition = rules.WeatherPreset = string.Empty;

        return new LockedSetup(
            match.HomeTeamId,
            match.AwayTeamId,
            match.TossWinnerTeamId,
            string.IsNullOrEmpty(match.TossDecision) ? null : match.TossDecision.ToLowerInvariant(),
            match.MatchType,
            match.OversPerInnings,
            rules.ToJson());
    }

    public void EnsureUnchanged(Match match)
    {
        if (From(match) != this)
            throw new AppException("scoring has started, so the teams, players, toss and rules can no longer be changed");
    }
}
