using System.Text;
using System.Text.Json;
using FluentAssertions;

namespace APITest
{
    [Collection("Sequential")]
    public class MatchSetupTest : IDisposable
    {
        internal record TeamCreateReturn(int TeamId);

        internal record PlayerCreateReturn(int PlayerId);

        internal record ClubCreateReturn(int ClubId);

        internal record SetupPlayerSelectionRequest(
            int PlayerId,
            bool IsCaptain,
            bool IsWicketKeeper,
            bool IsPlayingXi);

        internal record SetupRequest(
            string Name,
            string MatchType,
            int OversPerInnings,
            string Venue,
            DateTime Date,
            DateTime StartTime,
            int HomeTeamId,
            int AwayTeamId,
            int? TossWinnerTeamId,
            string? TossDecision,
            List<SetupPlayerSelectionRequest> HomeTeamSelections,
            List<SetupPlayerSelectionRequest> AwayTeamSelections);

        internal record SetupSelectionResponse(
            int PlayerId,
            string? PlayerName,
            bool IsPlayingXi,
            bool IsCaptain,
            bool IsWicketKeeper);

        internal record SetupMatchResponse(
            int MatchId,
            string Name,
            string MatchType,
            int OversPerInnings,
            string Venue,
            DateTime Date,
            DateTime StartTime,
            int HomeTeamId,
            int AwayTeamId,
            int? TossWinnerTeamId,
            string? TossDecision,
            string Status,
            string? Result);

        internal record SetupResponse(
            SetupMatchResponse Match,
            List<SetupSelectionResponse> HomeTeamSelections,
            List<SetupSelectionResponse> AwayTeamSelections,
            bool CanStart,
            List<string> ValidationErrors);

        private readonly HttpClient _httpClient = new() { BaseAddress = new Uri("http://localhost:4000") };
        private static readonly JsonSerializerOptions _jsonSerializerOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        public MatchSetupTest()
        {
            TestHelpers.AuthenticateAsAdminAsync(_httpClient).GetAwaiter().GetResult();
        }

        public void Dispose()
        {
            _httpClient.DeleteAsync("/match").GetAwaiter().GetResult();
            _httpClient.DeleteAsync("/team").GetAwaiter().GetResult();
            _httpClient.DeleteAsync("/player").GetAwaiter().GetResult();
            _httpClient.DeleteAsync("/club").GetAwaiter().GetResult();
        }

        [Fact]
        public async Task GivenCompleteMatchSetup_WhenCreatingSetup_ThenMatchReadyToStartIsReturned()
        {
            var homeClubId = await CreateClub("Hampshire CC");
            var awayClubId = await CreateClub("Surrey CC");
            var homeTeamId = await CreateTeam("Hampshire", homeClubId);
            var awayTeamId = await CreateTeam("Surrey", awayClubId);

            var homePlayers = await CreatePlayers("Home", 11, homeClubId);
            var awayPlayers = await CreatePlayers("Away", 11, awayClubId);

            var setupRequest = new SetupRequest(
                "Saturday Cup Match",
                "T20",
                20,
                "Loperwood Park",
                new DateTime(2026, 5, 2),
                new DateTime(2026, 5, 2, 13, 30, 0),
                homeTeamId,
                awayTeamId,
                homeTeamId,
                "Bat",
                BuildSelections(homePlayers, homePlayers[0], homePlayers[1]),
                BuildSelections(awayPlayers, awayPlayers[0], awayPlayers[1]));

            var response = await PostSetup(setupRequest);

            response.Match.Status.Should().Be("ReadyToStart");
            response.CanStart.Should().BeTrue();
            response.ValidationErrors.Should().BeEmpty();
            response.HomeTeamSelections.Should().HaveCount(11);
            response.AwayTeamSelections.Should().HaveCount(11);
            response.HomeTeamSelections.Should().ContainSingle(selection => selection.IsCaptain);
            response.HomeTeamSelections.Should().ContainSingle(selection => selection.IsWicketKeeper);
            response.AwayTeamSelections.Should().ContainSingle(selection => selection.IsCaptain);
            response.AwayTeamSelections.Should().ContainSingle(selection => selection.IsWicketKeeper);
        }

        [Fact]
        public async Task GivenIncompletePlayingXi_WhenCreatingSetup_ThenMatchIsNotReadyToStart()
        {
            var homeClubId = await CreateClub("Westfield CC");
            var awayClubId = await CreateClub("Riverside CC");
            var homeTeamId = await CreateTeam("Westfield", homeClubId);
            var awayTeamId = await CreateTeam("Riverside", awayClubId);

            var homePlayers = await CreatePlayers("HomeReserve", 10, homeClubId);
            var awayPlayers = await CreatePlayers("AwayReserve", 11, awayClubId);

            var setupRequest = new SetupRequest(
                "Friendly Fixture",
                "ODI",
                50,
                "Wellington Sports Ground",
                new DateTime(2026, 6, 12),
                new DateTime(2026, 6, 12, 10, 0, 0),
                homeTeamId,
                awayTeamId,
                null,
                null,
                BuildSelections(homePlayers, homePlayers[0], homePlayers[1]),
                BuildSelections(awayPlayers, awayPlayers[0], awayPlayers[1]));

            var response = await PostSetup(setupRequest);

            response.Match.Status.Should().Be("Draft");
            response.CanStart.Should().BeFalse();
            response.ValidationErrors.Should().Contain("Home playing XI must contain exactly 11 players.");
            response.ValidationErrors.Should().Contain("A toss winner must be selected before the match can start.");
            response.ValidationErrors.Should().Contain("A toss decision must be selected before the match can start.");
        }

        [Fact]
        public async Task GivenTeamsFromSameClub_WhenCreatingSetup_ThenClubPlayersCanBeSelectedForEitherTeam()
        {
            var clubId = await CreateClub("Unified CC");
            var homeTeamId = await CreateTeam("Unified First XI", clubId);
            var awayTeamId = await CreateTeam("Unified Second XI", clubId);
            var clubPlayers = await CreatePlayers("Unified", 22, clubId);

            var setupRequest = new SetupRequest(
                "Internal Trial Match",
                "T20",
                20,
                "Club Ground",
                new DateTime(2026, 7, 1),
                new DateTime(2026, 7, 1, 18, 0, 0),
                homeTeamId,
                awayTeamId,
                homeTeamId,
                "Bat",
                BuildSelections(clubPlayers.Take(11).ToList(), clubPlayers[0], clubPlayers[1]),
                BuildSelections(clubPlayers.Skip(11).Take(11).ToList(), clubPlayers[11], clubPlayers[12]));

            var response = await PostSetup(setupRequest);

            response.Match.Status.Should().Be("ReadyToStart");
            response.CanStart.Should().BeTrue();
            response.HomeTeamSelections.Should().HaveCount(11);
            response.AwayTeamSelections.Should().HaveCount(11);
        }

        private async Task<int> CreateClub(string name)
        {
            using var jsonContent = new StringContent(
                JsonSerializer.Serialize(new { name }),
                Encoding.UTF8,
                "application/json");

            var response = await _httpClient.PostAsync("/club", jsonContent);
            var responseObject = JsonSerializer.Deserialize<ClubCreateReturn?>(
                await response.Content.ReadAsStreamAsync(),
                _jsonSerializerOptions);

            return responseObject!.ClubId;
        }

        private async Task<int> CreateTeam(string name, int clubId)
        {
            using var jsonContent = new StringContent(
                JsonSerializer.Serialize(new { name, clubId }),
                Encoding.UTF8,
                "application/json");

            var response = await _httpClient.PostAsync("/team", jsonContent);
            var responseObject = JsonSerializer.Deserialize<TeamCreateReturn?>(
                await response.Content.ReadAsStreamAsync(),
                _jsonSerializerOptions);

            return responseObject!.TeamId;
        }

        private async Task<List<int>> CreatePlayers(string prefix, int count, int clubId)
        {
            var playerIds = new List<int>();

            for (var index = 1; index <= count; index++)
            {
                using var jsonContent = new StringContent(
                    JsonSerializer.Serialize(new { name = $"{prefix} Player {index}", clubId }),
                    Encoding.UTF8,
                    "application/json");

                var response = await _httpClient.PostAsync("/player", jsonContent);
                var responseObject = JsonSerializer.Deserialize<PlayerCreateReturn?>(
                    await response.Content.ReadAsStreamAsync(),
                    _jsonSerializerOptions);

                playerIds.Add(responseObject!.PlayerId);
            }

            return playerIds;
        }

        private async Task<SetupResponse> PostSetup(SetupRequest setupRequest)
        {
            using var jsonContent = new StringContent(
                JsonSerializer.Serialize(setupRequest),
                Encoding.UTF8,
                "application/json");

            var response = await _httpClient.PostAsync("/match/setup", jsonContent);
            response.EnsureSuccessStatusCode();

            return (await JsonSerializer.DeserializeAsync<SetupResponse>(
                await response.Content.ReadAsStreamAsync(),
                _jsonSerializerOptions))!;
        }

        private static List<SetupPlayerSelectionRequest> BuildSelections(
            IReadOnlyList<int> playerIds,
            int captainId,
            int wicketKeeperId)
        {
            return playerIds.Select(playerId => new SetupPlayerSelectionRequest(
                playerId,
                playerId == captainId,
                playerId == wicketKeeperId,
                true)).ToList();
        }
    }
}
