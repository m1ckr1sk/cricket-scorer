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
            string Name);

        internal record PlayerCreateReturn(
            int playerId);

        private readonly HttpClient _httpClient = new() { BaseAddress = new Uri("http://localhost:4000") };
        private static readonly JsonSerializerOptions _jsonSerializerOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        public PlayerTest()
        {

        }

        public void Dispose()
        {
            _httpClient.DeleteAsync("/player").GetAwaiter().GetResult();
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
                JsonSerializer.Serialize(Player),
                Encoding.UTF8,
                "application/json");

            var response = _httpClient.PostAsync("/player", jsonContent).GetAwaiter().GetResult();

            var responseObject = JsonSerializer.Deserialize<PlayerCreateReturn?>(
                response.Content.ReadAsStream(), _jsonSerializerOptions);


            return Task.FromResult<PlayerCreateReturn>(responseObject);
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

            var preReqContent = new[] {
                new Player(0,"Terry"),
                new Player(0,"Derek")
            };

            var expectedContent = new[] {
                new Player(0,"Derek")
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

            var expectedContent = new[] {
                new Player(0,"Terry")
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

            var prereqContent = new[] {
                new Player(null, "Loperwood Park")
            };

            var expectedContent = new[] {
                new Player(null, "Wellington")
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

                UpdateTeam(new Player(createdPlayer.playerId, playerData.Name));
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