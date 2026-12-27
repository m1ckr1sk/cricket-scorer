namespace WebApi.Services;

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using WebApi.Entities;
using WebApi.Helpers;
using WebApi.Models.Matches;
using WebApi.Repositories;

public interface ICricsheetService
{
    Task<CricsheetMatchDocument> GetCricsheet(int id);
    Task<int> CreateCricsheet(CricsheetMatchDocument model);
    Task<CricsheetMatchDocument> UpdateCricsheet(int id, CricsheetMatchDocument model);
    string SyncDocumentForInnings(
        string? existingJson,
        int inningsNumber,
        string battingTeamName,
        Match match,
        IReadOnlyList<MatchTeamSelection> selections,
        IReadOnlyDictionary<int, Team> teamsById,
        IReadOnlyDictionary<int, Player> playersById);
    string? AppendDelivery(
        string? existingJson,
        int inningsNumber,
        BallDelivery delivery,
        int? nonStrikerId,
        IReadOnlyDictionary<int, Player> playersById,
        LiveInningsState? completedSecondInnings = null,
        int? firstInningsRuns = null);
    string? RemoveLastDelivery(
        string? existingJson,
        int inningsNumber,
        BallDelivery removed,
        IReadOnlyDictionary<int, Player> playersById);
}

public class CricsheetService : ICricsheetService
{
    private const string CricsheetIdentityProvider = "cricsheet";

    private static readonly JsonSerializerOptions CricsheetSerializerOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly IMatchRepository _matchRepository;
    private readonly IClubRepository _clubRepository;
    private readonly ITeamRepository _teamRepository;
    private readonly IPlayerRepository _playerRepository;

    public CricsheetService(
        IMatchRepository matchRepository,
        IClubRepository clubRepository,
        ITeamRepository teamRepository,
        IPlayerRepository playerRepository)
    {
        _matchRepository = matchRepository;
        _clubRepository = clubRepository;
        _teamRepository = teamRepository;
        _playerRepository = playerRepository;
    }

    public async Task<CricsheetMatchDocument> GetCricsheet(int id)
    {
        var match = await _matchRepository.GetById(id);

        if (match == null)
            throw new KeyNotFoundException("match not found");

        if (string.IsNullOrWhiteSpace(match.CricsheetJson))
            throw new KeyNotFoundException("cricsheet schema not found for match");

        var document = JsonSerializer.Deserialize<CricsheetMatchDocument>(match.CricsheetJson, CricsheetSerializerOptions);

        if (document == null)
            throw new AppException("stored cricsheet schema is invalid");

        return document;
    }

    public async Task<int> CreateCricsheet(CricsheetMatchDocument model)
    {
        ValidateCricsheet(model);

        var match = BuildCricsheetSummary(model);
        match.CricsheetJson = SerializeCricsheet(model);

        var importResolution = await ResolveOrCreateTeamsAndPlayersAsync(model);
        match.HomeTeamId = importResolution.HomeTeamId;
        match.AwayTeamId = importResolution.AwayTeamId;
        match.TossWinnerTeamId = importResolution.TossWinnerTeamId ?? match.TossWinnerTeamId;

        var matchId = await _matchRepository.Create(match);

        if (importResolution.Selections.Count > 0)
        {
            foreach (var selection in importResolution.Selections)
                selection.MatchId = matchId;

            await _matchRepository.ReplaceSelections(matchId, importResolution.Selections);
        }

        if (importResolution.RegistryMappings.Count > 0)
        {
            await _playerRepository.UpsertExternalIdentityMappings(
                CricsheetIdentityProvider,
                importResolution.RegistryMappings);
        }

        return matchId;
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

    public string SyncDocumentForInnings(
        string? existingJson,
        int inningsNumber,
        string battingTeamName,
        Match match,
        IReadOnlyList<MatchTeamSelection> selections,
        IReadOnlyDictionary<int, Team> teamsById,
        IReadOnlyDictionary<int, Player> playersById)
    {
        CricsheetMatchDocument document;

        if (inningsNumber == 1 || string.IsNullOrWhiteSpace(existingJson))
        {
            document = BuildInitialCricsheetDocument(match, selections, teamsById, playersById);
        }
        else
        {
            document = JsonSerializer.Deserialize<CricsheetMatchDocument>(existingJson, CricsheetSerializerOptions)
                ?? BuildInitialCricsheetDocument(match, selections, teamsById, playersById);
        }

        while (document.Innings.Count < inningsNumber - 1)
            document.Innings.Add(new CricsheetInnings());

        if (document.Innings.Count < inningsNumber)
            document.Innings.Add(new CricsheetInnings { Team = battingTeamName });
        else
            document.Innings[inningsNumber - 1] = new CricsheetInnings { Team = battingTeamName };

        return SerializeCricsheet(document);
    }

    public string? AppendDelivery(
        string? existingJson,
        int inningsNumber,
        BallDelivery delivery,
        int? nonStrikerId,
        IReadOnlyDictionary<int, Player> playersById,
        LiveInningsState? completedSecondInnings = null,
        int? firstInningsRuns = null)
    {
        if (string.IsNullOrWhiteSpace(existingJson))
            return existingJson;

        var document = JsonSerializer.Deserialize<CricsheetMatchDocument>(existingJson, CricsheetSerializerOptions);
        if (document == null)
            return existingJson;

        AppendDeliveryToCricsheet(document, inningsNumber, delivery, nonStrikerId, playersById);

        if (completedSecondInnings is { IsComplete: true, InningsNumber: 2 } && firstInningsRuns.HasValue)
            UpdateCricsheetOutcome(document, completedSecondInnings, firstInningsRuns.Value);

        return SerializeCricsheet(document);
    }

    public string? RemoveLastDelivery(
        string? existingJson,
        int inningsNumber,
        BallDelivery removed,
        IReadOnlyDictionary<int, Player> playersById)
    {
        if (string.IsNullOrWhiteSpace(existingJson))
            return existingJson;

        var document = JsonSerializer.Deserialize<CricsheetMatchDocument>(existingJson, CricsheetSerializerOptions);
        if (document == null)
            return existingJson;

        if (LiveScoringEngine.IsBall(removed))
            RemoveLastDeliveryFromCricsheet(document, inningsNumber);
        else
            RemoveRetirementFromCricsheet(document, inningsNumber, removed, playersById);
        return SerializeCricsheet(document);
    }

    private static void ValidateCricsheet(CricsheetMatchDocument model)
    {
        var validationErrors = CricsheetMatchValidator.Validate(model);

        if (validationErrors.Count != 0)
            throw new AppException("Cricsheet validation failed: {0}", string.Join(" | ", validationErrors));
    }

    private static string SerializeCricsheet(CricsheetMatchDocument model)
    {
        return JsonSerializer.Serialize(model, CricsheetSerializerOptions);
    }

    private static string PlayerIdToGuid(int playerId)
    {
        return $"00000000-0000-0000-0000-{playerId:D12}";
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

        var homeSelections = selections.Where(selection => match.HomeTeamId.HasValue && selection.TeamId == match.HomeTeamId.Value).ToList();
        var awaySelections = selections.Where(selection => match.AwayTeamId.HasValue && selection.TeamId == match.AwayTeamId.Value).ToList();

        var registry = new Dictionary<string, string>();
        var homePlayers = new List<string>();
        var awayPlayers = new List<string>();

        foreach (var selection in homeSelections)
        {
            var name = playersById.TryGetValue(selection.PlayerId, out var player) ? player.Name ?? $"Player {selection.PlayerId}" : $"Player {selection.PlayerId}";
            homePlayers.Add(name);
            registry[name] = PlayerIdToGuid(selection.PlayerId);
        }

        foreach (var selection in awaySelections)
        {
            var name = playersById.TryGetValue(selection.PlayerId, out var player) ? player.Name ?? $"Player {selection.PlayerId}" : $"Player {selection.PlayerId}";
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
                BallsPerOver = match.MatchRules.BallsPerOver,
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
        CricsheetMatchDocument document,
        int inningsNumber,
        BallDelivery delivery,
        int? nonStrikerId,
        IReadOnlyDictionary<int, Player> playersById)
    {
        var inningsIndex = inningsNumber - 1;
        if (inningsIndex < 0 || inningsIndex >= document.Innings.Count)
            return;

        var innings = document.Innings[inningsIndex];

        if (!LiveScoringEngine.IsBall(delivery))
        {
            // Cricsheet has no event between balls, so a retirement goes on the ball before it.
            // One before the first ball of the innings has nowhere to go and is left out.
            FindLastDelivery(innings)?.Wickets.Add(BuildCricsheetWicket(delivery, playersById));
            return;
        }

        var cricsheetOverNumber = delivery.OverNumber - 1;

        var over = innings.Overs.FirstOrDefault(currentOver => currentOver.OverNumber == cricsheetOverNumber);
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
            wickets.Add(BuildCricsheetWicket(delivery, playersById));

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

    private static CricsheetWicket BuildCricsheetWicket(BallDelivery delivery, IReadOnlyDictionary<int, Player> playersById)
    {
        var dismissedId = delivery.DismissedBatsmanId!.Value;
        var playerOutName = playersById.TryGetValue(dismissedId, out var dismissed)
            ? dismissed.Name ?? $"Player {dismissedId}"
            : $"Player {dismissedId}";

        var fielders = new List<CricsheetWicketFielder>();
        if (delivery.FielderId.HasValue && playersById.TryGetValue(delivery.FielderId.Value, out var fielder))
            fielders.Add(new CricsheetWicketFielder { Name = fielder.Name ?? $"Player {delivery.FielderId.Value}" });

        return new CricsheetWicket
        {
            Kind = delivery.DismissalType,
            PlayerOut = playerOutName,
            Fielders = fielders
        };
    }

    private static CricsheetDelivery? FindLastDelivery(CricsheetInnings innings)
    {
        return innings.Overs.LastOrDefault(over => over.Deliveries.Count > 0)?.Deliveries[^1];
    }

    private static void RemoveRetirementFromCricsheet(
        CricsheetMatchDocument document,
        int inningsNumber,
        BallDelivery removed,
        IReadOnlyDictionary<int, Player> playersById)
    {
        var inningsIndex = inningsNumber - 1;
        if (inningsIndex < 0 || inningsIndex >= document.Innings.Count || !removed.DismissedBatsmanId.HasValue)
            return;

        var wickets = FindLastDelivery(document.Innings[inningsIndex])?.Wickets;
        var retirement = BuildCricsheetWicket(removed, playersById);
        if (wickets is { Count: > 0 }
            && wickets[^1].Kind == retirement.Kind
            && wickets[^1].PlayerOut == retirement.PlayerOut)
        {
            wickets.RemoveAt(wickets.Count - 1);
        }
    }

    private static void RemoveLastDeliveryFromCricsheet(CricsheetMatchDocument document, int inningsNumber)
    {
        var inningsIndex = inningsNumber - 1;
        if (inningsIndex < 0 || inningsIndex >= document.Innings.Count)
            return;

        var innings = document.Innings[inningsIndex];

        for (var index = innings.Overs.Count - 1; index >= 0; index--)
        {
            var over = innings.Overs[index];
            if (over.Deliveries.Count > 0)
            {
                over.Deliveries.RemoveAt(over.Deliveries.Count - 1);
                if (over.Deliveries.Count == 0)
                    innings.Overs.RemoveAt(index);
                return;
            }
        }
    }

    private static void UpdateCricsheetOutcome(CricsheetMatchDocument document, LiveInningsState secondInnings, int firstInningsRuns)
    {
        if (document.Info == null)
            return;

        if (secondInnings.Runs > firstInningsRuns)
        {
            document.Info.Outcome = new CricsheetOutcome
            {
                Winner = secondInnings.BattingTeamName,
                By = new CricsheetOutcomeBy { Wickets = 10 - secondInnings.Wickets }
            };
        }
        else if (secondInnings.Runs == firstInningsRuns)
        {
            document.Info.Outcome = new CricsheetOutcome { Result = "tie" };
        }
        else
        {
            document.Info.Outcome = new CricsheetOutcome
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

        return document.Innings.Count > 0 ? "Live" : "Draft";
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

    private async Task<CricsheetImportResolution> ResolveOrCreateTeamsAndPlayersAsync(
        CricsheetMatchDocument document)
    {
        var teams = document.Info?.Teams ?? [];
        var playersMap = document.Info?.Players ?? new Dictionary<string, List<string>>();
        var registryByName = document.Info?.Registry?.People ?? new Dictionary<string, string>();
        var tossWinner = document.Info?.Toss?.Winner;

        if (teams.Count < 2)
            return new CricsheetImportResolution();

        var homeTeamName = teams[0];
        var awayTeamName = teams[1];

        var existingClubs = (await _clubRepository.GetAll()).ToList();
        var existingTeams = (await _teamRepository.GetAll()).ToList();
        var existingPlayers = (await _playerRepository.GetAll()).ToList();
        var registryIds = registryByName.Values
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var ambiguousRegistryIds = registryByName
            .Where(entry => !string.IsNullOrWhiteSpace(entry.Value))
            .GroupBy(entry => entry.Value, StringComparer.Ordinal)
            .Where(group => group
                .Select(entry => entry.Key)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count() > 1)
            .Select(group => group.Key)
            .ToHashSet(StringComparer.Ordinal);
        var knownRegistryMappings = await _playerRepository.GetPlayerIdsByExternalIdentity(
            CricsheetIdentityProvider,
            registryIds);
        var importedRegistryMappings = new Dictionary<string, int>(StringComparer.Ordinal);

        var homeTeamResult = await ResolveOrCreateTeamAsync(
            homeTeamName,
            playersMap,
            registryByName,
            ambiguousRegistryIds,
            knownRegistryMappings,
            importedRegistryMappings,
            existingClubs,
            existingTeams,
            existingPlayers);
        var awayTeamResult = await ResolveOrCreateTeamAsync(
            awayTeamName,
            playersMap,
            registryByName,
            ambiguousRegistryIds,
            knownRegistryMappings,
            importedRegistryMappings,
            existingClubs,
            existingTeams,
            existingPlayers);

        int? tossWinnerTeamId = null;
        if (!string.IsNullOrWhiteSpace(tossWinner))
        {
            if (string.Equals(tossWinner, homeTeamName, StringComparison.OrdinalIgnoreCase))
                tossWinnerTeamId = homeTeamResult.TeamId;
            else if (string.Equals(tossWinner, awayTeamName, StringComparison.OrdinalIgnoreCase))
                tossWinnerTeamId = awayTeamResult.TeamId;
        }

        return new CricsheetImportResolution
        {
            HomeTeamId = homeTeamResult.TeamId,
            AwayTeamId = awayTeamResult.TeamId,
            TossWinnerTeamId = tossWinnerTeamId,
            Selections = [.. homeTeamResult.Selections, .. awayTeamResult.Selections],
            RegistryMappings = importedRegistryMappings
        };
    }

    private async Task<CricsheetTeamImportResult> ResolveOrCreateTeamAsync(
        string teamName,
        Dictionary<string, List<string>> playersMap,
        Dictionary<string, string> registryByName,
        HashSet<string> ambiguousRegistryIds,
        Dictionary<string, int> knownRegistryMappings,
        Dictionary<string, int> importedRegistryMappings,
        List<Club> existingClubs,
        List<Team> existingTeams,
        List<Player> existingPlayers)
    {
        var club = existingClubs.FirstOrDefault(c =>
            string.Equals(c.Name, teamName, StringComparison.OrdinalIgnoreCase));

        int clubId;
        if (club == null)
        {
            clubId = await _clubRepository.Create(new Club { Name = teamName });
            existingClubs.Add(new Club { ClubId = clubId, Name = teamName });
        }
        else
        {
            clubId = club.ClubId;
        }

        var team = existingTeams.FirstOrDefault(t =>
            t.ClubId == clubId &&
            string.Equals(t.Name, teamName, StringComparison.OrdinalIgnoreCase));

        int teamId;
        if (team == null)
        {
            teamId = await _teamRepository.Create(new Team { Name = teamName, ClubId = clubId });
            existingTeams.Add(new Team { TeamId = teamId, Name = teamName, ClubId = clubId });
        }
        else
        {
            teamId = team.TeamId;
        }

        var selections = new List<MatchTeamSelection>();
        var selectedPlayerIds = new HashSet<int>();
        var teamKey = playersMap.Keys.FirstOrDefault(k =>
            string.Equals(k, teamName, StringComparison.OrdinalIgnoreCase));

        if (teamKey != null)
        {
            foreach (var playerName in playersMap[teamKey])
            {
                if (string.IsNullOrWhiteSpace(playerName))
                    continue;

                var registryId = registryByName.TryGetValue(playerName, out var mappedRegistryId) && !string.IsNullOrWhiteSpace(mappedRegistryId)
                    ? mappedRegistryId
                    : null;
                if (!string.IsNullOrWhiteSpace(registryId) && ambiguousRegistryIds.Contains(registryId))
                    registryId = null;
                var mappedPlayerId = 0;
                var hasMappedRegistryPlayer = !string.IsNullOrWhiteSpace(registryId) && knownRegistryMappings.TryGetValue(registryId, out mappedPlayerId);
                var mappedPlayer = hasMappedRegistryPlayer
                    ? existingPlayers.FirstOrDefault(p =>
                        p.PlayerId == mappedPlayerId
                        && string.Equals(p.Name, playerName, StringComparison.OrdinalIgnoreCase))
                    : null;
                var existingPlayer = mappedPlayer
                    ?? existingPlayers.FirstOrDefault(p =>
                        p.ClubId == clubId &&
                        string.Equals(p.Name, playerName, StringComparison.OrdinalIgnoreCase));

                if (existingPlayer == null)
                {
                    var playerId = await _playerRepository.Create(new Player { Name = playerName, ClubId = clubId });
                    existingPlayer = new Player { PlayerId = playerId, Name = playerName, ClubId = clubId };
                    existingPlayers.Add(existingPlayer);
                }

                if (!string.IsNullOrWhiteSpace(registryId))
                {
                    knownRegistryMappings[registryId] = existingPlayer.PlayerId;
                    importedRegistryMappings[registryId] = existingPlayer.PlayerId;
                }

                if (selectedPlayerIds.Add(existingPlayer.PlayerId))
                {
                    selections.Add(new MatchTeamSelection
                    {
                        TeamId = teamId,
                        PlayerId = existingPlayer.PlayerId,
                        IsPlayingXi = true
                    });
                }
            }
        }

        return new CricsheetTeamImportResult
        {
            TeamId = teamId,
            Selections = selections
        };
    }

    private sealed class CricsheetImportResolution
    {
        public int? HomeTeamId { get; set; }
        public int? AwayTeamId { get; set; }
        public int? TossWinnerTeamId { get; set; }
        public List<MatchTeamSelection> Selections { get; set; } = [];
        public Dictionary<string, int> RegistryMappings { get; set; } = new(StringComparer.Ordinal);
    }

    private sealed class CricsheetTeamImportResult
    {
        public int TeamId { get; set; }
        public List<MatchTeamSelection> Selections { get; set; } = [];
    }
}
