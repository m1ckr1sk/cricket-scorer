using FluentAssertions;
using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace APITest
{
    [Collection("Sequential")]
    public class PlayerTest : IDisposable
    {
        internal record Player(
            int? Id,
            string Name,
            int ClubId,
            string? ClubName);

        internal record PlayerCreateReturn(
            int playerId);

        internal record ClubCreateReturn(
            int clubId);

        private readonly HttpClient _httpClient = new() { BaseAddress = new Uri("http://localhost:4000") };
        private static readonly JsonSerializerOptions _jsonSerializerOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        public PlayerTest()
        {
            TestHelpers.AuthenticateAsAdminAsync(_httpClient).GetAwaiter().GetResult();
        }

        public void Dispose()
        {
            _httpClient.DeleteAsync("/player").GetAwaiter().GetResult();
            _httpClient.DeleteAsync("/club").GetAwaiter().GetResult();
        }

        internal static async Task AssertTeamResponseWithContentAsync<Player>(
           Stopwatch stopwatch,
           HttpResponseMessage response,
           System.Net.HttpStatusCode expectedStatusCode,
           Player expectedContent)
        {
            TestHelpers.AssertCommonResponseParts(stopwatch, response, expectedStatusCode);
            Assert.Equal(TestHelpers._jsonMediaType, response.Content.Headers.ContentType?.MediaType);
            var responseObject = await JsonSerializer.DeserializeAsync<Player?>(
                await response.Content.ReadAsStreamAsync(), _jsonSerializerOptions);

            responseObject.Should().BeEquivalentTo(
                expectedContent,
                options =>
                {
                    options.Excluding(
                        member => member.DeclaringType == typeof(Player)
                                && member.Name.Equals("Id"));
                    options.Using<DateTime>(ctx => ctx.Subject.Should().BeSameDateAs(ctx.Expectation)).WhenTypeIs<DateTime>();
                    return options;
                }
                );
        }

        private void ClearDownPlayers()
        {
            _httpClient.DeleteAsync("/player").GetAwaiter().GetResult();
            _httpClient.DeleteAsync("/club").GetAwaiter().GetResult();
        }

        private void UpdateTeam(Player player)
        {
            using StringContent jsonContent = new(
                JsonSerializer.Serialize(player),
                Encoding.UTF8,
                "application/json");
            _httpClient.PutAsync($"/player/{player.Id}", jsonContent).GetAwaiter().GetResult();
        }

        private HttpResponseMessage? GetAllPlayers()
        {
            var response = _httpClient.GetAsync($"/player").GetAwaiter().GetResult();
            return response;
        }

        private HttpResponseMessage? GetPlayer(int id)
        {
            var response = _httpClient.GetAsync($"/player/{id}").GetAwaiter().GetResult();
            return response;
        }

        private Task<PlayerCreateReturn> CreatePlayer(Player Player)
        {
            using StringContent jsonContent = new(
                JsonSerializer.Serialize(new { Player.Name, Player.ClubId }),
                Encoding.UTF8,
                "application/json");

            var response = _httpClient.PostAsync("/player", jsonContent).GetAwaiter().GetResult();

            var responseObject = JsonSerializer.Deserialize<PlayerCreateReturn?>(
                response.Content.ReadAsStream(), _jsonSerializerOptions);


            return Task.FromResult<PlayerCreateReturn>(responseObject);
        }

        private Task<ClubCreateReturn> CreateClub(string name)
        {
            using StringContent jsonContent = new(
                JsonSerializer.Serialize(new { name }),
                Encoding.UTF8,
                "application/json");

            var response = _httpClient.PostAsync("/club", jsonContent).GetAwaiter().GetResult();

            var responseObject = JsonSerializer.Deserialize<ClubCreateReturn?>(
                response.Content.ReadAsStream(), _jsonSerializerOptions);

            return Task.FromResult<ClubCreateReturn>(responseObject);
        }

        private void DeleteTeam(int id)
        {
            _httpClient.DeleteAsync($"/player/{id}").GetAwaiter().GetResult();
        }

        [Fact]
        public async Task GivenEmptyPlayerList_WhenCallingPlayer_ThenEmptyListReturned()
        {
            // Arrange.
            ClearDownPlayers();
            var expectedStatusCode = System.Net.HttpStatusCode.OK;
            var stopwatch = Stopwatch.StartNew();
            // Act.
            var response = await _httpClient.GetAsync("/player");
            // Assert.
            await TestHelpers.AssertResponseWithEmptyArray(
                stopwatch,
                response,
                expectedStatusCode);
        }

        [Fact]
        public void GivenPlayerList_WhenCallingDeletePlayer_ThenDeletedPlayerNotReturned()
        {
            // Arrange.
            ClearDownPlayers();
            var expectedStatusCode = System.Net.HttpStatusCode.OK;

            var firstClub = CreateClub("Loperwood CC").Result;
            var secondClub = CreateClub("Wellington CC").Result;

            var preReqContent = new[] {
                new Player(0,"Terry", firstClub.clubId, "Loperwood CC"),
                new Player(0,"Derek", secondClub.clubId, "Wellington CC")
            };

            var expectedContent = new[] {
                new Player(0,"Derek", secondClub.clubId, "Wellington CC")
            };

            PlayerCreateReturn teanToDelete = CreatePlayer(preReqContent[0]).Result;
            List<PlayerCreateReturn> createdPlayers = new List<PlayerCreateReturn>();
            foreach (Player Player in preReqContent.Skip(1))
            {
                createdPlayers.Add(CreatePlayer(Player).Result);
            };

            // Act
            DeleteTeam(teanToDelete.playerId);

            var stopwatch = Stopwatch.StartNew();

            // Assert
            _ = TestHelpers.AssertResponseWithContentAsync(stopwatch,
                GetAllPlayers(),
                expectedStatusCode,
                expectedContent);
        }

        [Fact]
        public void GivenSinglePlayerList_WhenCallingTeam_ThenSinglePlayerReturned()
        {
            // Arrange.
            ClearDownPlayers();
            var expectedStatusCode = System.Net.HttpStatusCode.OK;

            var club = CreateClub("Loperwood CC").Result;

            var expectedContent = new[] {
                new Player(0,"Terry", club.clubId, "Loperwood CC")
            };

            // Act
            List<PlayerCreateReturn> createdPlayers = new List<PlayerCreateReturn>();
            foreach (Player Player in expectedContent)
            {
                createdPlayers.Add(CreatePlayer(Player).Result);
            }

            var stopwatch = Stopwatch.StartNew();

            _ = TestHelpers.AssertResponseWithContentAsync(stopwatch,
                GetAllPlayers(),
                expectedStatusCode,
                expectedContent);

        }

        [Fact]
        public void GivenSinglePlayerList_WhenCallingUpdatePlayer_ThenSinglePlayerUpdated()
        {
            // Arrange.
            ClearDownPlayers();
            var expectedStatusCode = System.Net.HttpStatusCode.OK;

            var club = CreateClub("Loperwood CC").Result;

            var prereqContent = new[] {
                new Player(null, "Loperwood Park", club.clubId, "Loperwood CC")
            };

            var expectedContent = new[] {
                new Player(null, "Wellington", club.clubId, "Loperwood CC")
            };

            List<PlayerCreateReturn> createdPlayers = new List<PlayerCreateReturn>();
            foreach (Player Player in prereqContent)
            {
                createdPlayers.Add(CreatePlayer(Player).Result);
            }

            var stopwatch = Stopwatch.StartNew();

            // Act.
            for (int teamIndex = 0; teamIndex < expectedContent.Length; teamIndex++)
            {
                PlayerCreateReturn createdPlayer = createdPlayers[teamIndex];
                Player playerData = expectedContent[teamIndex];

                UpdateTeam(new Player(createdPlayer.playerId, playerData.Name, playerData.ClubId, playerData.ClubName));
            }

            _ = TestHelpers.AssertResponseWithContentAsync(stopwatch,
                GetAllPlayers(),
                expectedStatusCode,
                expectedContent);
        }

        public override bool Equals(object? obj)
        {
            return obj is PlayerTest test;
        }

        public override int GetHashCode()
        {
            return 0;
        }
    }
}
