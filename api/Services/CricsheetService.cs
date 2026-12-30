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
    /// <summary>The document a match was imported with, or one built from its deliveries if it is scored here.</summary>
    Task<CricsheetMatchDocument> GetCricsheet(int id);
    Task<int> CreateCricsheet(CricsheetMatchDocument model);
    Task<CricsheetMatchDocument> UpdateCricsheet(int id, CricsheetMatchDocument model);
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
    private readonly ILiveScoringService _liveScoringService;

    public CricsheetService(
        IMatchRepository matchRepository,
        IClubRepository clubRepository,
        ITeamRepository teamRepository,
        IPlayerRepository playerRepository,
        ILiveScoringService liveScoringService)
    {
        _matchRepository = matchRepository;
        _clubRepository = clubRepository;
        _teamRepository = teamRepository;
        _playerRepository = playerRepository;
        _liveScoringService = liveScoringService;
    }

    public async Task<CricsheetMatchDocument> GetCricsheet(int id)
    {
        var match = await _matchRepository.GetById(id);

        if (match == null)
            throw new KeyNotFoundException("match not found");

        if ((await _matchRepository.GetInnings(id)).Any())
            return await _liveScoringService.ExportCricsheet(id);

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
