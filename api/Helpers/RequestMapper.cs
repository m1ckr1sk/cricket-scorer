namespace WebApi.Helpers;

using WebApi.Entities;

/// <summary>
/// Copies request models to entities. ApplyTo on an UpdateRequest is a partial update:
/// null and empty values leave the entity unchanged.
/// </summary>
public static class RequestMapper
{
    public static Club ToClub(this Models.Clubs.CreateRequest model) => new() { Name = model.Name };

    public static void ApplyTo(this Models.Clubs.UpdateRequest model, Club club)
    {
        club.Name = Keep(model.Name, club.Name);
    }

    public static Team ToTeam(this Models.Teams.CreateRequest model) => new()
    {
        Name = model.Name,
        ClubId = model.ClubId ?? 0
    };

    public static void ApplyTo(this Models.Teams.UpdateRequest model, Team team)
    {
        team.Name = Keep(model.Name, team.Name);
        team.ClubId = model.ClubId ?? team.ClubId;
    }

    public static Player ToPlayer(this Models.Players.CreateRequest model) => new()
    {
        Name = model.Name,
        ClubId = model.ClubId ?? 0
    };

    public static void ApplyTo(this Models.Players.UpdateRequest model, Player player)
    {
        player.Name = Keep(model.Name, player.Name);
        player.ClubId = model.ClubId ?? player.ClubId;
    }

    public static Match ToMatch(this Models.Matches.CreateRequest model) => new()
    {
        Name = model.Name,
        MatchType = model.MatchType,
        OversPerInnings = model.OversPerInnings,
        Venue = model.Venue,
        Date = model.Date,
        StartTime = model.StartTime,
        HomeTeamId = model.HomeTeamId,
        AwayTeamId = model.AwayTeamId,
        TossWinnerTeamId = model.TossWinnerTeamId,
        TossDecision = model.TossDecision
    };

    public static void ApplyTo(this Models.Matches.UpdateRequest model, Match match)
    {
        match.Name = Keep(model.Name, match.Name);
        match.MatchType = Keep(model.MatchType, match.MatchType);
        match.OversPerInnings = model.OversPerInnings ?? match.OversPerInnings;
        match.Venue = Keep(model.Venue, match.Venue);
        match.Date = model.Date ?? match.Date;
        match.StartTime = model.StartTime ?? match.StartTime;
        match.HomeTeamId = model.HomeTeamId ?? match.HomeTeamId;
        match.AwayTeamId = model.AwayTeamId ?? match.AwayTeamId;
        match.TossWinnerTeamId = model.TossWinnerTeamId ?? match.TossWinnerTeamId;
        match.TossDecision = Keep(model.TossDecision, match.TossDecision);
        match.Status = Keep(model.Status, match.Status);
        match.Result = Keep(model.Result, match.Result);
    }

    // Setup is a full replacement, so null values are copied too.
    public static void ApplyTo(this Models.Matches.SetupRequest model, Match match)
    {
        match.Name = model.Name;
        match.MatchType = model.MatchType;
        match.OversPerInnings = model.OversPerInnings;
        match.Venue = model.Venue;
        match.Date = model.Date;
        match.StartTime = model.StartTime;
        match.HomeTeamId = model.HomeTeamId;
        match.AwayTeamId = model.AwayTeamId;
        match.TossWinnerTeamId = model.TossWinnerTeamId;
        match.TossDecision = model.TossDecision;
    }

    private static string? Keep(string? newValue, string? currentValue)
        => string.IsNullOrEmpty(newValue) ? currentValue : newValue;
}
