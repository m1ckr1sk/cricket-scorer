using System.Globalization;
using WebApi.Entities;
using WebApi.Models.Matches;

namespace WebApi.Helpers;

/// <summary>Builds the Cricsheet document of a match scored here from its deliveries.</summary>
internal static class CricsheetExport
{
    private sealed record ScoredInnings(
        MatchInnings Innings,
        IReadOnlyList<BallDelivery> Deliveries,
        LiveScoringEngine.Computation Computation);

    public static CricsheetMatchDocument Build(LiveContext context)
    {
        var match = context.Match;
        var innings = context.Innings
            .Select(entry =>
            {
                var deliveries = context.DeliveriesByInnings[entry.InningsId];
                return new ScoredInnings(entry, deliveries, context.Compute(entry, deliveries, entry.StrikerPlayerId));
            })
            .ToList();

        var (homeTeamName, awayTeamName) = NameTeams(
            context.TeamsById.GetValueOrDefault(match.HomeTeamId ?? 0),
            context.TeamsById.GetValueOrDefault(match.AwayTeamId ?? 0));
        string TeamName(int? teamId) => teamId == match.HomeTeamId ? homeTeamName : awayTeamName;

        // Cricsheet identifies players by name, so no two in a match can share one.
        var namesById = new Dictionary<int, string>();
        var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var homePlayers = RegisterPlayers(match.HomeTeamId);
        var awayPlayers = RegisterPlayers(match.AwayTeamId);

        List<string> RegisterPlayers(int? teamId)
        {
            var names = new List<string>();
            foreach (var selection in context.Selections.Where(selection => selection.TeamId == teamId))
            {
                var name = MakeUnique(PlayerName(selection.PlayerId), usedNames);
                names.Add(name);
                namesById[selection.PlayerId] = name;
            }

            return names;
        }

        string PlayerName(int playerId)
        {
            var name = context.PlayersById.GetValueOrDefault(playerId)?.Name;
            return string.IsNullOrWhiteSpace(name) ? $"Player {playerId}" : name;
        }

        var choseToBat = string.Equals(match.TossDecision, "Bat", StringComparison.OrdinalIgnoreCase);

        return new CricsheetMatchDocument
        {
            Meta = new CricsheetMeta
            {
                DataVersion = "1.1.0",
                Created = DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Revision = 1
            },
            Info = new CricsheetInfo
            {
                BallsPerOver = match.MatchRules.BallsPerOver,
                Dates = match.Date.HasValue ? [match.Date.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)] : [],
                // A season is named after the year it starts in.
                Season = match.Date?.Year.ToString(CultureInfo.InvariantCulture),
                Venue = match.Venue,
                Teams = [homeTeamName, awayTeamName],
                MatchType = match.MatchType,
                Gender = match.MatchRules.Gender,
                // The app only has club teams.
                TeamType = "club",
                Overs = match.OversPerInnings,
                Toss = new CricsheetToss
                {
                    Winner = match.TossWinnerTeamId.HasValue ? TeamName(match.TossWinnerTeamId) : null,
                    Decision = choseToBat ? "bat" : "field"
                },
                Outcome = BuildOutcome(match, innings, TeamName),
                Players = new Dictionary<string, List<string>>
                {
                    [homeTeamName] = homePlayers,
                    [awayTeamName] = awayPlayers
                },
                Registry = new CricsheetRegistry
                {
                    People = namesById.ToDictionary(player => player.Value, player => PlayerIdToGuid(player.Key))
                }
            },
            Innings = innings
                .Select(entry => BuildInnings(
                    entry,
                    TeamName(entry.Innings.BattingTeamId),
                    playerId => namesById.GetValueOrDefault(playerId) ?? PlayerName(playerId),
                    match.MatchRules.NoBallRunsValue))
                // An innings that was started but had no balls bowled is not part of the match record.
                .Where(entry => entry.Overs.Count > 0)
                .ToList()
        };
    }

    private static CricsheetInnings BuildInnings(ScoredInnings scored, string teamName, Func<int, string> nameOf, int noBallRunsValue)
    {
        var innings = new CricsheetInnings { Team = teamName };

        foreach (var (delivery, nonStrikerId) in scored.Deliveries.Zip(scored.Computation.NonStrikers))
        {
            if (!LiveScoringEngine.IsBall(delivery))
            {
                // Cricsheet has no event between balls, so a retirement goes on the ball before it.
                // One before the first ball of the innings has nowhere to go and is left out.
                innings.Overs.LastOrDefault()?.Deliveries[^1].Wickets.Add(BuildWicket(delivery, nameOf));
                continue;
            }

            // Cricsheet counts overs from zero.
            var over = innings.Overs.LastOrDefault();
            if (over?.OverNumber != delivery.OverNumber - 1)
            {
                over = new CricsheetOver { OverNumber = delivery.OverNumber - 1 };
                innings.Overs.Add(over);
            }

            over.Deliveries.Add(new CricsheetDelivery
            {
                Batter = nameOf(delivery.BatsmanId),
                Bowler = nameOf(delivery.BowlerId),
                // The last batter standing has no partner.
                NonStriker = nonStrikerId.HasValue ? nameOf(nonStrikerId.Value) : null,
                Runs = new CricsheetRuns
                {
                    Batter = delivery.RunsScored,
                    Extras = delivery.ExtraRuns,
                    Total = delivery.RunsScored + delivery.ExtraRuns
                },
                Extras = BuildExtras(delivery, noBallRunsValue),
                Wickets = delivery.DismissedBatsmanId.HasValue && !string.IsNullOrWhiteSpace(delivery.DismissalType)
                    ? [BuildWicket(delivery, nameOf)]
                    : []
            });
        }

        return innings;
    }

    private static CricsheetExtras? BuildExtras(BallDelivery delivery, int noBallRunsValue)
    {
        // Anything beyond the no-ball itself was run as byes.
        var noBalls = Math.Min(delivery.ExtraRuns, noBallRunsValue);

        return delivery.Extras switch
        {
            ExtraType.Wide => new CricsheetExtras { Wides = delivery.ExtraRuns },
            ExtraType.NoBall => new CricsheetExtras
            {
                NoBalls = noBalls,
                Byes = delivery.ExtraRuns > noBalls ? delivery.ExtraRuns - noBalls : null
            },
            ExtraType.Bye => new CricsheetExtras { Byes = delivery.ExtraRuns },
            ExtraType.LegBye => new CricsheetExtras { LegByes = delivery.ExtraRuns },
            _ => null
        };
    }

    private static CricsheetWicket BuildWicket(BallDelivery delivery, Func<int, string> nameOf)
    {
        return new CricsheetWicket
        {
            Kind = delivery.DismissalType?.Trim().ToLowerInvariant(),
            PlayerOut = nameOf(delivery.DismissedBatsmanId!.Value),
            Fielders = new[] { delivery.FielderId, delivery.SecondFielderId }
                .OfType<int>()
                .Select(fielderId => new CricsheetWicketFielder { Name = nameOf(fielderId) })
                .ToList()
        };
    }

    /// <summary>The outcome, or null while the match is still undecided.</summary>
    private static CricsheetOutcome? BuildOutcome(Match match, IReadOnlyList<ScoredInnings> innings, Func<int?, string> teamName)
    {
        if (innings.Count < 2 || !innings[1].Computation.State.IsComplete)
            return match.Status == MatchStatus.Completed ? new CricsheetOutcome { Result = "no result" } : null;

        var second = innings[1].Computation.State;
        var lead = second.Runs - innings[0].Computation.State.Runs;

        return lead switch
        {
            0 => new CricsheetOutcome { Result = "tie" },
            > 0 => new CricsheetOutcome
            {
                Winner = teamName(innings[1].Innings.BattingTeamId),
                By = new CricsheetOutcomeBy { Wickets = second.WicketsInHand }
            },
            _ => new CricsheetOutcome
            {
                Winner = teamName(innings[0].Innings.BattingTeamId),
                By = new CricsheetOutcomeBy { Runs = -lead }
            }
        };
    }

    private static string PlayerIdToGuid(int playerId) => $"00000000-0000-0000-0000-{playerId:D12}";

    private static string MakeUnique(string name, HashSet<string> usedNames)
    {
        var candidate = name;
        for (var number = 2; !usedNames.Add(candidate); number++)
            candidate = $"{name} ({number})";

        return candidate;
    }

    private static (string Home, string Away) NameTeams(Team? home, Team? away)
    {
        var homeName = home?.Name ?? string.Empty;
        var awayName = away?.Name ?? string.Empty;
        if (!string.Equals(homeName, awayName, StringComparison.OrdinalIgnoreCase))
            return (homeName, awayName);

        // Club sides are often just called "1st XI".
        var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return (MakeUnique($"{home?.ClubName} {homeName}".Trim(), usedNames), MakeUnique($"{away?.ClubName} {awayName}".Trim(), usedNames));
    }
}
