namespace WebApi.Helpers;

using System.Globalization;
using WebApi.Models.Matches;

public static class CricsheetMatchValidator
{
    private static readonly HashSet<string> SupportedCricsheetVersions = new(StringComparer.Ordinal)
    {
        "1.0.0",
        "1.1.0"
    };

    private static readonly System.Text.RegularExpressions.Regex CricsheetRegistryIdPattern =
        new("^[0-9a-f]{8}$", System.Text.RegularExpressions.RegexOptions.Compiled);

    public static IReadOnlyList<string> Validate(CricsheetMatchDocument document)
    {
        var errors = new List<string>();

        if (document.Meta == null)
        {
            errors.Add("meta is required.");
        }
        else
        {
            if (string.IsNullOrWhiteSpace(document.Meta.DataVersion)
                || !SupportedCricsheetVersions.Contains(document.Meta.DataVersion))
            {
                errors.Add($"meta.data_version must be one of: {string.Join(", ", SupportedCricsheetVersions)}.");
            }

            if (!IsIsoDate(document.Meta.Created))
                errors.Add("meta.created must be an ISO date in yyyy-MM-dd format.");

            if (!document.Meta.Revision.HasValue || document.Meta.Revision.Value < 1)
                errors.Add("meta.revision must be a positive integer.");
        }

        if (document.Info == null)
        {
            errors.Add("info is required.");
            return errors;
        }

        if (!document.Info.BallsPerOver.HasValue || document.Info.BallsPerOver.Value < 1)
            errors.Add("info.balls_per_over must be a positive integer.");

        if (document.Info.Dates.Count == 0 || document.Info.Dates.Any(date => !IsIsoDate(date)))
            errors.Add("info.dates must contain one or more ISO dates in yyyy-MM-dd format.");

        if (string.IsNullOrWhiteSpace(document.Info.MatchType))
            errors.Add("info.match_type is required.");

        if (string.IsNullOrWhiteSpace(document.Info.Gender))
            errors.Add("info.gender is required.");

        if (string.IsNullOrWhiteSpace(document.Info.TeamType))
            errors.Add("info.team_type is required.");

        if (string.IsNullOrWhiteSpace(document.Info.Season))
            errors.Add("info.season is required.");

        if (document.Info.Teams.Count != 2 || document.Info.Teams.Any(string.IsNullOrWhiteSpace))
            errors.Add("info.teams must contain exactly two team names.");

        if (document.Info.Toss == null)
        {
            errors.Add("info.toss is required.");
        }
        else
        {
            if (string.IsNullOrWhiteSpace(document.Info.Toss.Decision))
                errors.Add("info.toss.decision is required.");

            if (string.IsNullOrWhiteSpace(document.Info.Toss.Winner))
                errors.Add("info.toss.winner is required.");
            else if (!document.Info.Teams.Contains(document.Info.Toss.Winner))
                errors.Add("info.toss.winner must be one of info.teams.");
        }

        if (document.Info.Outcome == null)
        {
            errors.Add("info.outcome is required.");
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(document.Info.Outcome.Winner)
                && !document.Info.Teams.Contains(document.Info.Outcome.Winner))
            {
                errors.Add("info.outcome.winner must be one of info.teams.");
            }

            if (string.IsNullOrWhiteSpace(document.Info.Outcome.Winner)
                && string.IsNullOrWhiteSpace(document.Info.Outcome.Result))
            {
                errors.Add("info.outcome must include either winner or result.");
            }
        }

        if (document.Info.Registry?.People == null || document.Info.Registry.People.Count == 0)
        {
            errors.Add("info.registry.people is required.");
        }
        else
        {
            foreach (var entry in document.Info.Registry.People)
            {
                if (string.IsNullOrWhiteSpace(entry.Key))
                    errors.Add("info.registry.people keys must not be empty.");

                if (!IsSupportedRegistryIdentifier(entry.Value))
                    errors.Add($"info.registry.people['{entry.Key}'] must be an 8-character lowercase hex Cricsheet id or a UUID.");
            }
        }

        if (document.Info.Players.Count == 0)
        {
            errors.Add("info.players is required.");
        }
        else
        {
            foreach (var teamEntry in document.Info.Players)
            {
                if (!document.Info.Teams.Contains(teamEntry.Key))
                    errors.Add($"info.players contains an unexpected team '{teamEntry.Key}'.");

                if (teamEntry.Value.Count == 0)
                    errors.Add($"info.players['{teamEntry.Key}'] must contain at least one player.");
            }
        }

        var registeredPeople = document.Info.Registry?.People?.Keys.ToHashSet(StringComparer.Ordinal)
            ?? new HashSet<string>(StringComparer.Ordinal);

        foreach (var playerEntry in document.Info.Players)
        {
            foreach (var playerName in playerEntry.Value)
            {
                if (!registeredPeople.Contains(playerName))
                    errors.Add($"info.registry.people is missing '{playerName}'.");
            }
        }

        foreach (var playerOfMatch in document.Info.PlayerOfMatch)
        {
            if (!registeredPeople.Contains(playerOfMatch))
                errors.Add($"info.player_of_match contains '{playerOfMatch}', which is not present in info.registry.people.");
        }

        if (document.Innings.Count == 0)
            errors.Add("innings must contain at least one innings entry.");

        foreach (var innings in document.Innings)
        {
            if (string.IsNullOrWhiteSpace(innings.Team))
            {
                errors.Add("innings.team is required.");
            }
            else if (!document.Info.Teams.Contains(innings.Team))
            {
                errors.Add($"innings.team '{innings.Team}' must be one of info.teams.");
            }

            if (innings.Forfeited == true)
                continue;

            if (innings.Overs.Count == 0)
                errors.Add($"innings for '{innings.Team}' must contain overs unless it is forfeited.");

            foreach (var over in innings.Overs)
            {
                if (!over.OverNumber.HasValue || over.OverNumber.Value < 0)
                    errors.Add($"innings '{innings.Team}' contains an invalid over number.");

                if (over.Deliveries.Count == 0)
                    errors.Add($"innings '{innings.Team}' over {over.OverNumber} must contain deliveries.");

                foreach (var delivery in over.Deliveries)
                {
                    ValidateDelivery(delivery, registeredPeople, innings.Team ?? "unknown", over.OverNumber ?? -1, errors);
                }
            }
        }

        return errors;
    }

    private static void ValidateDelivery(
        CricsheetDelivery delivery,
        HashSet<string> registeredPeople,
        string team,
        int overNumber,
        List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(delivery.Batter))
            errors.Add($"innings '{team}' over {overNumber} has a delivery without batter.");
        else if (!registeredPeople.Contains(delivery.Batter))
            errors.Add($"innings '{team}' over {overNumber} references unknown batter '{delivery.Batter}'.");

        if (string.IsNullOrWhiteSpace(delivery.Bowler))
            errors.Add($"innings '{team}' over {overNumber} has a delivery without bowler.");
        else if (!registeredPeople.Contains(delivery.Bowler))
            errors.Add($"innings '{team}' over {overNumber} references unknown bowler '{delivery.Bowler}'.");

        if (string.IsNullOrWhiteSpace(delivery.NonStriker))
            errors.Add($"innings '{team}' over {overNumber} has a delivery without non_striker.");
        else if (!registeredPeople.Contains(delivery.NonStriker))
            errors.Add($"innings '{team}' over {overNumber} references unknown non_striker '{delivery.NonStriker}'.");

        if (delivery.Runs == null)
        {
            errors.Add($"innings '{team}' over {overNumber} has a delivery without runs.");
        }
        else
        {
            if (!delivery.Runs.Batter.HasValue || !delivery.Runs.Extras.HasValue || !delivery.Runs.Total.HasValue)
            {
                errors.Add($"innings '{team}' over {overNumber} has an incomplete runs object.");
            }
            else if (delivery.Runs.Total.Value != delivery.Runs.Batter.Value + delivery.Runs.Extras.Value)
            {
                errors.Add($"innings '{team}' over {overNumber} has runs.total that does not equal batter plus extras.");
            }
        }

        var extraTotal = (delivery.Extras?.Byes ?? 0)
            + (delivery.Extras?.LegByes ?? 0)
            + (delivery.Extras?.NoBalls ?? 0)
            + (delivery.Extras?.Penalty ?? 0)
            + (delivery.Extras?.Wides ?? 0);

        if (delivery.Runs?.Extras is int declaredExtras && declaredExtras != extraTotal)
            errors.Add($"innings '{team}' over {overNumber} has runs.extras that does not match the extras breakdown.");

        foreach (var wicket in delivery.Wickets)
        {
            if (string.IsNullOrWhiteSpace(wicket.Kind))
                errors.Add($"innings '{team}' over {overNumber} has a wicket without kind.");

            if (string.IsNullOrWhiteSpace(wicket.PlayerOut))
            {
                errors.Add($"innings '{team}' over {overNumber} has a wicket without player_out.");
            }
            else if (!registeredPeople.Contains(wicket.PlayerOut))
            {
                errors.Add($"innings '{team}' over {overNumber} references unknown player_out '{wicket.PlayerOut}'.");
            }

            foreach (var fielder in wicket.Fielders)
            {
                if (string.IsNullOrWhiteSpace(fielder.Name))
                {
                    errors.Add($"innings '{team}' over {overNumber} has a wicket fielder without name.");
                }
                else if (!registeredPeople.Contains(fielder.Name))
                {
                    errors.Add($"innings '{team}' over {overNumber} references unknown wicket fielder '{fielder.Name}'.");
                }
            }
        }
    }

    private static bool IsIsoDate(string? value)
    {
        return !string.IsNullOrWhiteSpace(value)
            && DateOnly.TryParseExact(
                value,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out _);
    }

    private static bool IsSupportedRegistryIdentifier(string? value)
    {
        return !string.IsNullOrWhiteSpace(value)
            && (CricsheetRegistryIdPattern.IsMatch(value) || Guid.TryParse(value, out _));
    }
}
