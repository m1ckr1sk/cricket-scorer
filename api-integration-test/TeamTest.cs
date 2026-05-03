using FluentAssertions;
using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace APITest
{
    [Collection("Sequential")]
    public class TeamTest : IDisposable
    {
        internal record Team(
            int? Id,
            string Name,
            int ClubId,
            string? ClubName);

        internal record TeamCreateReturn(
            int teamId);

        internal record ClubCreateReturn(
            int clubId);

        private readonly HttpClient _httpClient = new() { BaseAddress = new Uri("http://localhost:4000") };
        private static readonly JsonSerializerOptions _jsonSerializerOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        public TeamTest()
        {
            TestHelpers.AuthenticateAsAdminAsync(_httpClient).GetAwaiter().GetResult();
        }

        public void Dispose()
        {
            _httpClient.DeleteAsync("/team").GetAwaiter().GetResult();
            _httpClient.DeleteAsync("/club").GetAwaiter().GetResult();
        }

        internal static async Task AssertTeamResponseWithContentAsync<Team>(
           Stopwatch stopwatch,
           HttpResponseMessage response,
           System.Net.HttpStatusCode expectedStatusCode,
           Team expectedContent)
        {
            TestHelpers.AssertCommonResponseParts(stopwatch, response, expectedStatusCode);
            Assert.Equal(TestHelpers._jsonMediaType, response.Content.Headers.ContentType?.MediaType);
            var responseObject = await JsonSerializer.DeserializeAsync<Team?>(
                await response.Content.ReadAsStreamAsync(), _jsonSerializerOptions);

            responseObject.Should().BeEquivalentTo(
                expectedContent,
                options =>
                {
                    options.Excluding(
                        member => member.DeclaringType == typeof(Team)
                                && member.Name.Equals("Id"));
                    options.Using<DateTime>(ctx => ctx.Subject.Should().BeSameDateAs(ctx.Expectation)).WhenTypeIs<DateTime>();
                    return options;
                }
                );
        }

        private void ClearDownTeams()
        {
            _httpClient.DeleteAsync("/team").GetAwaiter().GetResult();
            _httpClient.DeleteAsync("/club").GetAwaiter().GetResult();
        }

        private void UpdateTeam(Team team)
        {
            using StringContent jsonContent = new(
                JsonSerializer.Serialize(team),
                Encoding.UTF8,
                "application/json");
            _httpClient.PutAsync($"/team/{team.Id}", jsonContent).GetAwaiter().GetResult();
        }

        private HttpResponseMessage? GetAllTeams()
        {
            var response = _httpClient.GetAsync($"/team").GetAwaiter().GetResult();
            return response;
        }

        private HttpResponseMessage? GetTeam(int id)
        {
            var response = _httpClient.GetAsync($"/team/{id}").GetAwaiter().GetResult();
            return response;
        }

        private Task<TeamCreateReturn> CreateTeam(Team Team)
        {
            using StringContent jsonContent = new(
                JsonSerializer.Serialize(new { Team.Name, Team.ClubId }),
                Encoding.UTF8,
                "application/json");

            var response = _httpClient.PostAsync("/team", jsonContent).GetAwaiter().GetResult();

            var responseObject = JsonSerializer.Deserialize<TeamCreateReturn?>(
                response.Content.ReadAsStream(), _jsonSerializerOptions);


            return Task.FromResult<TeamCreateReturn>(responseObject);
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
            _httpClient.DeleteAsync($"/team/{id}").GetAwaiter().GetResult();
        }

        [Fact]
        public async Task GivenEmptyTeamList_WhenCallingTeam_ThenEmptyListReturned()
        {
            // Arrange.
            ClearDownTeams();
            var expectedStatusCode = System.Net.HttpStatusCode.OK;
            var stopwatch = Stopwatch.StartNew();
            // Act.
            var response = await _httpClient.GetAsync("/team");
            // Assert.
            await TestHelpers.AssertResponseWithEmptyArray(
                stopwatch,
                response,
                expectedStatusCode);
        }

        [Fact]
        public void GivenTeamList_WhenCallingDeleteTeam_ThenDeletedTeamNotReturned()
        {
            // Arrange.
            ClearDownTeams();
            var expectedStatusCode = System.Net.HttpStatusCode.OK;

            var firstClub = CreateClub("Loperwood CC").Result;
            var secondClub = CreateClub("Wellington CC").Result;

            var preReqContent = new[] {
                new Team(0,"Loperwood Park", firstClub.clubId, "Loperwood CC"),
                new Team(0,"Wellington", secondClub.clubId, "Wellington CC")
            };

            var expectedContent = new[] {
                new Team(0,"Wellington", secondClub.clubId, "Wellington CC")
            };

            TeamCreateReturn teanToDelete = CreateTeam(preReqContent[0]).Result;
            List<TeamCreateReturn> createdTeams = new List<TeamCreateReturn>();
            foreach (Team Team in preReqContent.Skip(1))
            {
                createdTeams.Add(CreateTeam(Team).Result);
            };

            // Act
            DeleteTeam(teanToDelete.teamId);

            var stopwatch = Stopwatch.StartNew();

            // Assert
            _ = TestHelpers.AssertResponseWithContentAsync(stopwatch,
                GetAllTeams(),
                expectedStatusCode,
                expectedContent);
        }

        [Fact]
        public void GivenSingleTeamList_WhenCallingTeam_ThenSingleTeamReturned()
        {
            // Arrange.
            ClearDownTeams();
            var expectedStatusCode = System.Net.HttpStatusCode.OK;

            var club = CreateClub("Loperwood CC").Result;

            var expectedContent = new[] {
                new Team(0,"Loperwood Park", club.clubId, "Loperwood CC")
            };

            // Act
            List<TeamCreateReturn> createdTeams = new List<TeamCreateReturn>();
            foreach (Team Team in expectedContent)
            {
                createdTeams.Add(CreateTeam(Team).Result);
            }

            var stopwatch = Stopwatch.StartNew();

            _ = TestHelpers.AssertResponseWithContentAsync(stopwatch,
                GetAllTeams(),
                expectedStatusCode,
                expectedContent);

        }

        [Fact]
        public void GivenSingleTeamList_WhenCallingUpdateTeam_ThenSingleTeamUpdated()
        {
            // Arrange.
            ClearDownTeams();
            var expectedStatusCode = System.Net.HttpStatusCode.OK;

            var club = CreateClub("Loperwood CC").Result;

            var prereqContent = new[] {
                new Team(null, "Loperwood Park", club.clubId, "Loperwood CC")
            };

            var expectedContent = new[] {
                new Team(null, "Wellington", club.clubId, "Loperwood CC")
            };

            List<TeamCreateReturn> createdTeams = new List<TeamCreateReturn>();
            foreach (Team Team in prereqContent)
            {
                createdTeams.Add(CreateTeam(Team).Result);
            }

            var stopwatch = Stopwatch.StartNew();

            // Act.
            for (int teamIndex = 0; teamIndex < expectedContent.Length; teamIndex++)
            {
                TeamCreateReturn createdTeam = createdTeams[teamIndex];
                Team teamData = expectedContent[teamIndex];

                UpdateTeam(new Team(createdTeam.teamId, teamData.Name, teamData.ClubId, teamData.ClubName));
            }

            _ = TestHelpers.AssertResponseWithContentAsync(stopwatch,
                GetAllTeams(),
                expectedStatusCode,
                expectedContent);
        }

        public override bool Equals(object? obj)
        {
            return obj is TeamTest test;
        }

        public override int GetHashCode()
        {
            return 0;
        }
    }
}
