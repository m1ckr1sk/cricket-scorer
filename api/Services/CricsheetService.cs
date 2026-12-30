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
        int battingTeamId,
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
        int noBallRunsValue,
        LiveInningsState? completedSecondInnings = null,
        int? firstInningsRuns = null);
    string? RemoveLastDelivery(
        string? existingJson,
        int inningsNumber,
        BallDelivery removed,
        IReadOnlyDictionary<int, Player> playersById);
    string? RecordNoResult(string? existingJson);
    string? ClearOutcome(string? existingJson);
    /// <summary>Copies the details that can change after scoring starts to the document.</summary>
    string? SyncDetails(string? existingJson, Match match);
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

        // An innings that was started but had no balls bowled is not part of the match record.
        document.Innings.RemoveAll(innings => innings.Overs.Count == 0 && innings.Forfeited != true);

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

        if ((await _matchRepository.GetInnings(id)).Any())
            throw new AppException("this match is scored here, so its Cricsheet document cannot be replaced");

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
        int battingTeamId,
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

        // Teams are stored home first, and may have been renamed to tell them apart.
        var battingTeamName = document.Info?.Teams.ElementAtOrDefault(battingTeamId == match.HomeTeamId ? 0 : 1);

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
        int noBallRunsValue,
        LiveInningsState? completedSecondInnings = null,
        int? firstInningsRuns = null)
    {
        if (string.IsNullOrWhiteSpace(existingJson))
            return existingJson;

        var document = JsonSerializer.Deserialize<CricsheetMatchDocument>(existingJson, CricsheetSerializerOptions);
        if (document == null)
            return existingJson;

        AppendDeliveryToCricsheet(document, inningsNumber, delivery, nonStrikerId, playersById, noBallRunsValue);

        if (document.Info != null)
        {
            document.Info.Outcome = completedSecondInnings is { IsComplete: true, InningsNumber: 2 } && firstInningsRuns.HasValue
                ? BuildCricsheetOutcome(document, completedSecondInnings, firstInningsRuns.Value)
                : null;
        }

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

        // Whatever was undone, the match is no longer decided.
        if (document.Info != null)
            document.Info.Outcome = null;

        return SerializeCricsheet(document);
    }

    public string? RecordNoResult(string? existingJson)
    {
        if (string.IsNullOrWhiteSpace(existingJson))
            return existingJson;

        var document = JsonSerializer.Deserialize<CricsheetMatchDocument>(existingJson, CricsheetSerializerOptions);
        if (document?.Info == null || document.Info.Outcome != null)
            return existingJson;

        document.Info.Outcome = new CricsheetOutcome { Result = "no result" };
        return SerializeCricsheet(document);
    }

    public string? ClearOutcome(string? existingJson)
        => UpdateInfo(existingJson, info => info.Outcome = null);

    public string? SyncDetails(string? existingJson, Match match)
        => UpdateInfo(existingJson, info => SetDetails(info, match));

    private static string? UpdateInfo(string? existingJson, Action<CricsheetInfo> update)
    {
        if (string.IsNullOrWhiteSpace(existingJson))
            return existingJson;

        var document = JsonSerializer.Deserialize<CricsheetMatchDocument>(existingJson, CricsheetSerializerOptions);
        if (document?.Info == null)
            return existingJson;

        update(document.Info);
        return SerializeCricsheet(document);
    }

    private static void SetDetails(CricsheetInfo info, Match match)
    {
        info.Venue = match.Venue;
        info.Dates = match.Date.HasValue ? [match.Date.Value.ToString("yyyy-MM-dd")] : [];
        // A season is named after the year it starts in.
        info.Season = match.Date?.Year.ToString(CultureInfo.InvariantCulture);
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
        var homeTeam = match.HomeTeamId.HasValue ? teamsById.GetValueOrDefault(match.HomeTeamId.Value) : null;
        var awayTeam = match.AwayTeamId.HasValue ? teamsById.GetValueOrDefault(match.AwayTeamId.Value) : null;
        var (homeTeamName, awayTeamName) = NameTeams(homeTeam, awayTeam);

        // Cricsheet identifies players by name, so no two in a match can share one.
        var registry = new Dictionary<string, string>();
        var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var homePlayers = RegisterPlayers(match.HomeTeamId);
        var awayPlayers = RegisterPlayers(match.AwayTeamId);

        List<string> RegisterPlayers(int? teamId)
        {
            var names = new List<string>();
            foreach (var selection in selections.Where(selection => selection.TeamId == teamId))
            {
                var name = MakeUnique(PlayerName(selection.PlayerId, playersById), usedNames);
                names.Add(name);
                registry[name] = PlayerIdToGuid(selection.PlayerId);
            }

            return names;
        }

        var tossWinnerName = match.TossWinnerTeamId == null
            ? null
            : match.TossWinnerTeamId == match.HomeTeamId ? homeTeamName : awayTeamName;
        var choseToBat = string.Equals(match.TossDecision, "Bat", StringComparison.OrdinalIgnoreCase);

        var document = new CricsheetMatchDocument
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
                Teams = [homeTeamName, awayTeamName],
                MatchType = match.MatchType,
                Gender = match.MatchRules.Gender,
                // The app only has club teams.
                TeamType = "club",
                Overs = match.OversPerInnings,
                Toss = new CricsheetToss
                {
                    Winner = tossWinnerName,
                    Decision = choseToBat ? "bat" : "field"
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

        SetDetails(document.Info, match);
        return document;
    }

    private static void AppendDeliveryToCricsheet(
        CricsheetMatchDocument document,
        int inningsNumber,
        BallDelivery delivery,
        int? nonStrikerId,
        IReadOnlyDictionary<int, Player> playersById,
        int noBallRunsValue)
    {
        var inningsIndex = inningsNumber - 1;
        if (inningsIndex < 0 || inningsIndex >= document.Innings.Count)
            return;

        var innings = document.Innings[inningsIndex];

        if (!LiveScoringEngine.IsBall(delivery))
        {
            // Cricsheet has no event between balls, so a retirement goes on the ball before it.
            // One before the first ball of the innings has nowhere to go and is left out.
            FindLastDelivery(innings)?.Wickets.Add(BuildCricsheetWicket(document, delivery, playersById));
            return;
        }

        var cricsheetOverNumber = delivery.OverNumber - 1;

        var over = innings.Overs.FirstOrDefault(currentOver => currentOver.OverNumber == cricsheetOverNumber);
        if (over == null)
        {
            over = new CricsheetOver { OverNumber = cricsheetOverNumber };
            innings.Overs.Add(over);
        }

        CricsheetExtras? extras = null;
        if (!string.IsNullOrWhiteSpace(delivery.Extras))
        {
            // Anything beyond the no-ball itself was run as byes.
            var noBalls = Math.Min(delivery.ExtraRuns, noBallRunsValue);
            extras = delivery.Extras switch
            {
                "Wide" => new CricsheetExtras { Wides = delivery.ExtraRuns },
                "NoBall" => new CricsheetExtras
                {
                    NoBalls = noBalls,
                    Byes = delivery.ExtraRuns > noBalls ? delivery.ExtraRuns - noBalls : null
                },
                "Bye" => new CricsheetExtras { Byes = delivery.ExtraRuns },
                "LegBye" => new CricsheetExtras { LegByes = delivery.ExtraRuns },
                _ => null
            };
        }

        var wickets = new List<CricsheetWicket>();
        if (delivery.DismissedBatsmanId.HasValue && !string.IsNullOrWhiteSpace(delivery.DismissalType))
            wickets.Add(BuildCricsheetWicket(document, delivery, playersById));

        over.Deliveries.Add(new CricsheetDelivery
        {
            Batter = NameInDocument(document, delivery.BatsmanId, playersById),
            Bowler = NameInDocument(document, delivery.BowlerId, playersById),
            // The last batter standing has no partner.
            NonStriker = nonStrikerId.HasValue ? NameInDocument(document, nonStrikerId.Value, playersById) : null,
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

    private static CricsheetWicket BuildCricsheetWicket(
        CricsheetMatchDocument document,
        BallDelivery delivery,
        IReadOnlyDictionary<int, Player> playersById)
    {
        return new CricsheetWicket
        {
            Kind = delivery.DismissalType?.Trim().ToLowerInvariant(),
            PlayerOut = NameInDocument(document, delivery.DismissedBatsmanId!.Value, playersById),
            Fielders = new[] { delivery.FielderId, delivery.SecondFielderId }
                .Where(fielderId => fielderId.HasValue)
                .Select(fielderId => new CricsheetWicketFielder { Name = NameInDocument(document, fielderId!.Value, playersById) })
                .ToList()
        };
    }

    private static string PlayerName(int playerId, IReadOnlyDictionary<int, Player> playersById)
    {
        var name = playersById.GetValueOrDefault(playerId)?.Name;
        return string.IsNullOrWhiteSpace(name) ? $"Player {playerId}" : name;
    }

    /// <summary>The name a player was registered under, which can differ from their own if two players share it.</summary>
    private static string NameInDocument(CricsheetMatchDocument document, int playerId, IReadOnlyDictionary<int, Player> playersById)
    {
        var id = PlayerIdToGuid(playerId);
        return document.Info?.Registry?.People.FirstOrDefault(person => person.Value == id).Key
            ?? PlayerName(playerId, playersById);
    }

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
        var retirement = BuildCricsheetWicket(document, removed, playersById);
        if (wickets is { Count: > 0 }
            && string.Equals(wickets[^1].Kind, retirement.Kind, StringComparison.OrdinalIgnoreCase)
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

    private static CricsheetOutcome BuildCricsheetOutcome(CricsheetMatchDocument document, LiveInningsState secondInnings, int firstInningsRuns)
    {
        if (secondInnings.Runs == firstInningsRuns)
            return new CricsheetOutcome { Result = "tie" };

        return secondInnings.Runs > firstInningsRuns
            ? new CricsheetOutcome
            {
                Winner = document.Innings[1].Team,
                By = new CricsheetOutcomeBy { Wickets = secondInnings.WicketsInHand }
            }
            : new CricsheetOutcome
            {
                Winner = document.Innings[0].Team,
                By = new CricsheetOutcomeBy { Runs = firstInningsRuns - secondInnings.Runs }
            };
    }

    private static Match BuildCricsheetSummary(CricsheetMatchDocument document)
    {
        var teams = document.Info!.Teams;
        var eventName = document.Info.Event?.Name;
        var firstDate = ParseFirstDate(document.Info.Dates);

        return new Match
        {
            Name = Shorten(string.IsNullOrWhiteSpace(eventName)
                ? $"{teams[0]} vs {teams[1]}"
                : $"{teams[0]} vs {teams[1]} - {eventName}", 100),
            MatchType = document.Info.MatchType,
            OversPerInnings = document.Info.Overs,
            Venue = document.Info.Venue,
            Date = firstDate,
            StartTime = firstDate,
            TossDecision = document.Info.Toss?.Decision,
            Status = DetermineCricsheetStatus(document),
            Result = Shorten(BuildResultSummary(document.Info.Outcome), 200)
        };
    }

    /// <summary>These are built from several parts, so they can be too long for their column when no part is.</summary>
    private static string? Shorten(string? text, int maxLength)
        => text?.Length > maxLength ? $"{text[..(maxLength - 3)]}..." : text;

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
