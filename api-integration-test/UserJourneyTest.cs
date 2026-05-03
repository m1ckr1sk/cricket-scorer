using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using FluentAssertions;

namespace APITest
{
    /// <summary>
    /// BDD-style integration tests for the main user journeys described in the project brief.
    /// Each test represents a complete user scenario, narrated from the user's perspective.
    /// </summary>
    [Collection("Sequential")]
    public class UserJourneyTest : IDisposable
    {
        private sealed record LoginResponse(string Token, string Username, string Role, DateTime ExpiresAtUtc);

        private record ClubCreateReturn(int ClubId);
        private record TeamCreateReturn(int TeamId);
        private record PlayerCreateReturn(int PlayerId);
        private record MatchCreateReturn(int MatchId);

        private record SetupPlayerSelectionRequest(
            int PlayerId,
            bool IsCaptain,
            bool IsWicketKeeper,
            bool IsPlayingXi);

        private record SetupRequest(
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

        private record SetupSelectionResponse(
            int PlayerId,
            string? PlayerName,
            bool IsPlayingXi,
            bool IsCaptain,
            bool IsWicketKeeper);

        private record SetupMatchResponse(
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

        private record SetupResponse(
            SetupMatchResponse Match,
            List<SetupSelectionResponse> HomeTeamSelections,
            List<SetupSelectionResponse> AwayTeamSelections,
            bool CanStart,
            List<string> ValidationErrors);

        private static readonly JsonSerializerOptions _jsonOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        private readonly HttpClient _adminClient = new() { BaseAddress = new Uri("http://localhost:4000") };

        public UserJourneyTest()
        {
            TestHelpers.AuthenticateAsAdminAsync(_adminClient).GetAwaiter().GetResult();
        }

        public void Dispose()
        {
            _adminClient.DeleteAsync("/match").GetAwaiter().GetResult();
            _adminClient.DeleteAsync("/player").GetAwaiter().GetResult();
            _adminClient.DeleteAsync("/team").GetAwaiter().GetResult();
            _adminClient.DeleteAsync("/club").GetAwaiter().GetResult();
        }

        // ─── Journey 1: Scorer authentication ────────────────────────────────────

        [Fact]
        public async Task Journey_ScorerLogsIn_AndCanAccessProtectedResources()
        {
            // Given I am a registered scorer with valid credentials
            using var scorerClient = new HttpClient { BaseAddress = new Uri("http://localhost:4000") };

            // When I submit my credentials to the login endpoint
            var loginResponse = await scorerClient.PostAsync(
                "/auth/login",
                TestHelpers.GetJsonStringContent(new { username = "scorer", password = "scorer123!" }));

            // Then I receive a bearer token
            loginResponse.StatusCode.Should().Be(HttpStatusCode.OK);
            var loginBody = await JsonSerializer.DeserializeAsync<LoginResponse>(
                await loginResponse.Content.ReadAsStreamAsync(), _jsonOptions);

            loginBody!.Token.Should().NotBeNullOrEmpty();
            loginBody.Username.Should().Be("scorer");
            loginBody.Role.Should().Be("scorer");

            // And when I attach the token to subsequent requests
            scorerClient.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", loginBody.Token);

            // Then I can read match data
            var matchesResponse = await scorerClient.GetAsync("/match");
            matchesResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        [Fact]
        public async Task Journey_AnonymousUserTriesToCreateAMatch_AndIsRejected()
        {
            // Given I have not authenticated
            using var anonymousClient = new HttpClient { BaseAddress = new Uri("http://localhost:4000") };

            // When I attempt to create a match without a bearer token
            var response = await anonymousClient.PostAsync(
                "/match",
                TestHelpers.GetJsonStringContent(new
                {
                    venue = "Loperwood Park",
                    date = new DateTime(2026, 6, 1)
                }));

            // Then the request is rejected as unauthorized
            response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        // ─── Journey 2: Admin sets up clubs, teams, and players ──────────────────

        [Fact]
        public async Task Journey_AdminRegistersClubsTeamsAndPlayers_AndAllEntitiesAreRetrievable()
        {
            // Given I am logged in as an admin

            // When I register two cricket clubs
            var hampshireClubId = await CreateClub("Hampshire CC");
            var surreyClubId = await CreateClub("Surrey CC");

            // And create a team for each club
            var hampshireTeamId = await CreateTeam("Hampshire", hampshireClubId);
            var surreyTeamId = await CreateTeam("Surrey", surreyClubId);

            // And register 11 players per club
            var hampshirePlayers = await CreatePlayers("Hampshire", 11, hampshireClubId);
            var surreyPlayers = await CreatePlayers("Surrey", 11, surreyClubId);

            // Then all clubs are listed
            var clubsResponse = await _adminClient.GetAsync("/club");
            clubsResponse.StatusCode.Should().Be(HttpStatusCode.OK);
            var clubsBody = await clubsResponse.Content.ReadAsStringAsync();
            clubsBody.Should().Contain("Hampshire CC");
            clubsBody.Should().Contain("Surrey CC");

            // And all teams are listed
            var teamsResponse = await _adminClient.GetAsync("/team");
            teamsResponse.StatusCode.Should().Be(HttpStatusCode.OK);
            var teamsBody = await teamsResponse.Content.ReadAsStringAsync();
            teamsBody.Should().Contain("Hampshire");
            teamsBody.Should().Contain("Surrey");

            // And all players are listed
            var playersResponse = await _adminClient.GetAsync("/player");
            playersResponse.StatusCode.Should().Be(HttpStatusCode.OK);
            var playersBody = await playersResponse.Content.ReadAsStringAsync();
            playersBody.Should().Contain("Hampshire Player 1");
            playersBody.Should().Contain("Surrey Player 1");

            // And the correct number of players exist for each club
            hampshirePlayers.Should().HaveCount(11);
            surreyPlayers.Should().HaveCount(11);
        }

        // ─── Journey 3: Scorer configures a complete match ────────────────────────

        [Fact]
        public async Task Journey_ScorerSetsUpACompleteT20Match_AndMatchIsReadyToStart()
        {
            // Given I am logged in as a scorer
            using var scorerClient = new HttpClient { BaseAddress = new Uri("http://localhost:4000") };
            await TestHelpers.AuthenticateAsScorerAsync(scorerClient);

            // And two clubs with teams and 11 players each have been registered by an admin
            var homeClubId = await CreateClub("Northside CC");
            var awayClubId = await CreateClub("Southside CC");
            var homeTeamId = await CreateTeam("Northside", homeClubId);
            var awayTeamId = await CreateTeam("Southside", awayClubId);
            var homePlayers = await CreatePlayers("North", 11, homeClubId);
            var awayPlayers = await CreatePlayers("South", 11, awayClubId);

            // When I configure a T20 match with both squads, a venue, date, and toss result
            var setupRequest = new SetupRequest(
                Name: "Saturday T20 Cup",
                MatchType: "T20",
                OversPerInnings: 20,
                Venue: "Loperwood Park",
                Date: new DateTime(2026, 7, 4),
                StartTime: new DateTime(2026, 7, 4, 13, 0, 0),
                HomeTeamId: homeTeamId,
                AwayTeamId: awayTeamId,
                TossWinnerTeamId: homeTeamId,
                TossDecision: "Bat",
                HomeTeamSelections: BuildSelections(homePlayers, homePlayers[0], homePlayers[1]),
                AwayTeamSelections: BuildSelections(awayPlayers, awayPlayers[0], awayPlayers[1]));

            var setupResponse = await scorerClient.PostAsync(
                "/match/setup",
                Serialize(setupRequest));

            // Then the match is accepted and marked as ready to start
            setupResponse.StatusCode.Should().Be(HttpStatusCode.OK);
            var setup = await Deserialize<SetupResponse>(setupResponse);

            setup.Match.Status.Should().Be("ReadyToStart");
            setup.CanStart.Should().BeTrue();
            setup.ValidationErrors.Should().BeEmpty();

            // And both squads show exactly 11 players with captain and wicket keeper assigned
            setup.HomeTeamSelections.Should().HaveCount(11);
            setup.AwayTeamSelections.Should().HaveCount(11);
            setup.HomeTeamSelections.Should().ContainSingle(s => s.IsCaptain);
            setup.HomeTeamSelections.Should().ContainSingle(s => s.IsWicketKeeper);
            setup.AwayTeamSelections.Should().ContainSingle(s => s.IsCaptain);
            setup.AwayTeamSelections.Should().ContainSingle(s => s.IsWicketKeeper);

            // And the match details are saved correctly
            setup.Match.Name.Should().Be("Saturday T20 Cup");
            setup.Match.MatchType.Should().Be("T20");
            setup.Match.OversPerInnings.Should().Be(20);
            setup.Match.Venue.Should().Be("Loperwood Park");
        }

        // ─── Journey 4: Validation prevents an incomplete match from starting ─────

        [Fact]
        public async Task Journey_ScorerSubmitsIncompleteSquad_AndMatchIsNotReadyToStart()
        {
            // Given I am logged in as a scorer
            using var scorerClient = new HttpClient { BaseAddress = new Uri("http://localhost:4000") };
            await TestHelpers.AuthenticateAsScorerAsync(scorerClient);

            // And one team only has 10 players registered
            var homeClubId = await CreateClub("Valley CC");
            var awayClubId = await CreateClub("Hillside CC");
            var homeTeamId = await CreateTeam("Valley", homeClubId);
            var awayTeamId = await CreateTeam("Hillside", awayClubId);
            var homePlayers = await CreatePlayers("Valley", 10, homeClubId); // only 10
            var awayPlayers = await CreatePlayers("Hillside", 11, awayClubId);

            // And no toss has been decided
            var setupRequest = new SetupRequest(
                Name: "Pre-season Friendly",
                MatchType: "T20",
                OversPerInnings: 20,
                Venue: "Valley Ground",
                Date: new DateTime(2026, 8, 10),
                StartTime: new DateTime(2026, 8, 10, 14, 0, 0),
                HomeTeamId: homeTeamId,
                AwayTeamId: awayTeamId,
                TossWinnerTeamId: null,
                TossDecision: null,
                HomeTeamSelections: BuildSelections(homePlayers, homePlayers[0], homePlayers[1]),
                AwayTeamSelections: BuildSelections(awayPlayers, awayPlayers[0], awayPlayers[1]));

            // When I submit the incomplete match setup
            var setupResponse = await scorerClient.PostAsync(
                "/match/setup",
                Serialize(setupRequest));

            // Then the request is accepted but the match is not ready to start
            setupResponse.StatusCode.Should().Be(HttpStatusCode.OK);
            var setup = await Deserialize<SetupResponse>(setupResponse);

            setup.Match.Status.Should().Be("Draft");
            setup.CanStart.Should().BeFalse();

            // And the response explains why the match cannot start
            setup.ValidationErrors.Should().Contain("Home playing XI must contain exactly 11 players.");
            setup.ValidationErrors.Should().Contain("A toss winner must be selected before the match can start.");
            setup.ValidationErrors.Should().Contain("A toss decision must be selected before the match can start.");
        }

        // ─── Journey 5: Role-based access control ─────────────────────────────────

        [Fact]
        public async Task Journey_ScorerTriesToDeleteAClub_AndIsBlocked()
        {
            // Given I am logged in as a scorer (not an admin)
            using var scorerClient = new HttpClient { BaseAddress = new Uri("http://localhost:4000") };
            await TestHelpers.AuthenticateAsScorerAsync(scorerClient);

            // And a club has been created by an admin
            var clubId = await CreateClub("Premier CC");

            // When I attempt to delete that club
            var deleteResponse = await scorerClient.DeleteAsync($"/club/{clubId}");

            // Then the request is rejected as forbidden
            deleteResponse.StatusCode.Should().Be(HttpStatusCode.Forbidden);

            // And the club still exists
            var clubsResponse = await _adminClient.GetAsync("/club");
            var clubsBody = await clubsResponse.Content.ReadAsStringAsync();
            clubsBody.Should().Contain("Premier CC");
        }

        // ─── Journey 6: Match setup can be updated after initial creation ─────────

        [Fact]
        public async Task Journey_ScorerUpdatesMatchSetupWithToss_AndMatchBecomesReadyToStart()
        {
            // Given a match has been set up without a toss result (not yet ready to start)
            var homeClubId = await CreateClub("Eastwood CC");
            var awayClubId = await CreateClub("Westwood CC");
            var homeTeamId = await CreateTeam("Eastwood", homeClubId);
            var awayTeamId = await CreateTeam("Westwood", awayClubId);
            var homePlayers = await CreatePlayers("East", 11, homeClubId);
            var awayPlayers = await CreatePlayers("West", 11, awayClubId);

            var initialSetupRequest = new SetupRequest(
                Name: "Club Championship Final",
                MatchType: "ODI",
                OversPerInnings: 50,
                Venue: "County Ground",
                Date: new DateTime(2026, 9, 5),
                StartTime: new DateTime(2026, 9, 5, 11, 0, 0),
                HomeTeamId: homeTeamId,
                AwayTeamId: awayTeamId,
                TossWinnerTeamId: null,
                TossDecision: null,
                HomeTeamSelections: BuildSelections(homePlayers, homePlayers[0], homePlayers[1]),
                AwayTeamSelections: BuildSelections(awayPlayers, awayPlayers[0], awayPlayers[1]));

            var createResponse = await _adminClient.PostAsync("/match/setup", Serialize(initialSetupRequest));
            createResponse.EnsureSuccessStatusCode();
            var initialSetup = await Deserialize<SetupResponse>(createResponse);

            initialSetup.CanStart.Should().BeFalse("toss has not yet been decided");
            initialSetup.ValidationErrors.Should().Contain("A toss winner must be selected before the match can start.");

            var matchId = initialSetup.Match.MatchId;

            // When the toss is completed and the setup is updated
            var updatedSetupRequest = initialSetupRequest with
            {
                TossWinnerTeamId = awayTeamId,
                TossDecision = "Field"
            };

            var updateResponse = await _adminClient.PutAsync(
                $"/match/{matchId}/setup",
                Serialize(updatedSetupRequest));

            // Then the match is now ready to start
            updateResponse.StatusCode.Should().Be(HttpStatusCode.OK);
            var updatedSetup = await Deserialize<SetupResponse>(updateResponse);

            updatedSetup.Match.Status.Should().Be("ReadyToStart");
            updatedSetup.CanStart.Should().BeTrue();
            updatedSetup.ValidationErrors.Should().BeEmpty();
            updatedSetup.Match.TossDecision.Should().Be("Field");
            updatedSetup.Match.TossWinnerTeamId.Should().Be(awayTeamId);
        }

        // ─── Helpers ──────────────────────────────────────────────────────────────

        private async Task<int> CreateClub(string name)
        {
            var response = await _adminClient.PostAsync("/club", Serialize(new { name }));
            response.EnsureSuccessStatusCode();
            var result = await Deserialize<ClubCreateReturn>(response);
            return result!.ClubId;
        }

        private async Task<int> CreateTeam(string name, int clubId)
        {
            var response = await _adminClient.PostAsync("/team", Serialize(new { name, clubId }));
            response.EnsureSuccessStatusCode();
            var result = await Deserialize<TeamCreateReturn>(response);
            return result!.TeamId;
        }

        private async Task<List<int>> CreatePlayers(string prefix, int count, int clubId)
        {
            var playerIds = new List<int>();
            for (var i = 1; i <= count; i++)
            {
                var response = await _adminClient.PostAsync(
                    "/player",
                    Serialize(new { name = $"{prefix} Player {i}", clubId }));
                response.EnsureSuccessStatusCode();
                var result = await Deserialize<PlayerCreateReturn>(response);
                playerIds.Add(result!.PlayerId);
            }
            return playerIds;
        }

        private static List<SetupPlayerSelectionRequest> BuildSelections(
            IReadOnlyList<int> playerIds,
            int captainId,
            int wicketKeeperId)
        {
            return playerIds.Select(id => new SetupPlayerSelectionRequest(
                id,
                IsCaptain: id == captainId,
                IsWicketKeeper: id == wicketKeeperId,
                IsPlayingXi: true)).ToList();
        }

        private static StringContent Serialize<T>(T model) =>
            new(JsonSerializer.Serialize(model), Encoding.UTF8, "application/json");

        private static async Task<T> Deserialize<T>(HttpResponseMessage response) =>
            (await JsonSerializer.DeserializeAsync<T>(
                await response.Content.ReadAsStreamAsync(),
                _jsonOptions))!;
    }
}
