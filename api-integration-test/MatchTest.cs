using FluentAssertions;
using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace APITest
{
    [Collection("Sequential")]
    public class CricketMatchTest : IDisposable
    {
        internal record CricketMatch(
            int? Id,
            string Venue,
            DateTime Date,
            string? Result);

        internal record CricketMatchCreateReturn(
            int matchId);

        private readonly HttpClient _httpClient = new() { BaseAddress = new Uri("http://localhost:4000") };
        private static readonly JsonSerializerOptions _jsonSerializerOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        public CricketMatchTest()
        {
            TestHelpers.AuthenticateAsAdminAsync(_httpClient).GetAwaiter().GetResult();
        }

        public void Dispose()
        {
            _httpClient.DeleteAsync("/match").GetAwaiter().GetResult();
        }

        internal static async Task AssertCricketMatchResponseWithContentAsync<CricketMatch>(
           Stopwatch stopwatch,
           HttpResponseMessage response,
           System.Net.HttpStatusCode expectedStatusCode,
           CricketMatch expectedContent)
        {
            TestHelpers.AssertCommonResponseParts(stopwatch, response, expectedStatusCode);
            Assert.Equal(TestHelpers._jsonMediaType, response.Content.Headers.ContentType?.MediaType);
            var responseObject = await JsonSerializer.DeserializeAsync<CricketMatch?>(
                await response.Content.ReadAsStreamAsync(), _jsonSerializerOptions);

            responseObject.Should().BeEquivalentTo(
                expectedContent,
                options =>
                {
                    options.Excluding(
                        member => member.DeclaringType == typeof(CricketMatch)
                                && member.Name.Equals("Id"));
                    options.Using<DateTime>(ctx => ctx.Subject.Should().BeSameDateAs(ctx.Expectation)).WhenTypeIs<DateTime>();
                    return options;
                }
                );
        }

        private void ClearDownCricketMatches()
        {
            _httpClient.DeleteAsync("/match").GetAwaiter().GetResult();
        }

        private void UpdateCricketMatch(CricketMatch cricketMatch)
        {
            using StringContent jsonContent = new(
                JsonSerializer.Serialize(cricketMatch),
                Encoding.UTF8,
                "application/json");
            _httpClient.PutAsync($"/match/{cricketMatch.Id}", jsonContent).GetAwaiter().GetResult();
        }

        private HttpResponseMessage? GetAllCricketMatches()
        {
            var response = _httpClient.GetAsync($"/match").GetAwaiter().GetResult();
            return response;
        }

        private HttpResponseMessage? GetCricketMatch(int id)
        {
            var response = _httpClient.GetAsync($"/match/{id}").GetAwaiter().GetResult();
            return response;
        }

        private Task<CricketMatchCreateReturn> CreateCricketMatch(CricketMatch cricketMatch)
        {
            using StringContent jsonContent = new(
                JsonSerializer.Serialize(cricketMatch),
                Encoding.UTF8,
                "application/json");

            var response =  _httpClient.PostAsync("/match", jsonContent).GetAwaiter().GetResult();

            var responseObject = JsonSerializer.Deserialize<CricketMatchCreateReturn?>(
                response.Content.ReadAsStream(), _jsonSerializerOptions);


            return Task.FromResult<CricketMatchCreateReturn>(responseObject);
        }

        private void DeleteCricketMatch(int id)
        {
            _httpClient.DeleteAsync($"/match/{id}").GetAwaiter().GetResult();
        }

        [Fact]
        public async Task GivenEmptyCricketMatchList_WhenCallingCricketMatch_ThenEmptyListReturned()
        {
            // Arrange.
            ClearDownCricketMatches();
            var expectedStatusCode = System.Net.HttpStatusCode.OK;
            var stopwatch = Stopwatch.StartNew();
            // Act.
            var response = await _httpClient.GetAsync("/match");
            // Assert.
            await TestHelpers.AssertResponseWithEmptyArray(
                stopwatch,
                response,
                expectedStatusCode);
        }

        [Fact]
        public async Task GivenCricketMatchList_WhenCallingDeleteCricketMatch_ThenDeletedCricketMatchNotReturned()
        {
            // Arrange.
            ClearDownCricketMatches();
            var expectedStatusCode = System.Net.HttpStatusCode.OK;

            var preReqContent = new[] {
                new CricketMatch(0,"Loperwood Park", new DateTime(2023,11,1,0,0,0), null),
                new CricketMatch(0,"Wellington Sports Ground", new DateTime(2022,1,14,0,0,0), null)
            };

            var expectedContent = new[] {
                new CricketMatch(0,"Wellington Sports Ground", new DateTime(2022,1,14,0,0,0), null)
            };

            CricketMatchCreateReturn matchToDelete = CreateCricketMatch(preReqContent[0]).Result;
            List<CricketMatchCreateReturn> createdCricketMatches = new List<CricketMatchCreateReturn>();
            foreach (CricketMatch cricketMatch in preReqContent.Skip(1))
            {
                createdCricketMatches.Add(CreateCricketMatch(cricketMatch).Result);
            };

            // Act
            DeleteCricketMatch(matchToDelete.matchId);

            var stopwatch = Stopwatch.StartNew();

            // Assert
            await TestHelpers.AssertResponseWithContentAsync(stopwatch,
                GetAllCricketMatches(),
                expectedStatusCode,
                expectedContent);
        }

        [Fact]
        public async Task GivenSingleCricketMatchList_WhenCallingCricketMatch_ThenSingleCricketMatchReturned()
        {
            // Arrange.
            ClearDownCricketMatches();
            var expectedStatusCode = System.Net.HttpStatusCode.OK;

            var expectedContent = new[] {
                new CricketMatch(0,"Loperwood Park", new DateTime(2023,11,1,0,0,0), null)
            };

            // Act
            List<CricketMatchCreateReturn> createdCricketMatches = new List<CricketMatchCreateReturn>();
            foreach ( CricketMatch cricketMatch in expectedContent )
            {
                createdCricketMatches.Add(CreateCricketMatch(cricketMatch).Result);
            }
            
            var stopwatch = Stopwatch.StartNew();


            // Assert.
            for (int cricketMatchIndex = 0; cricketMatchIndex < expectedContent.Length; cricketMatchIndex++)
            {
                await AssertCricketMatchResponseWithContentAsync(
                stopwatch,
                GetCricketMatch(createdCricketMatches[cricketMatchIndex].matchId),
                expectedStatusCode,
                expectedContent[cricketMatchIndex]);
            }
        }

        [Fact]
        public async Task GivenSingleCricketMatchList_WhenCallingUpdateCricketMatch_ThenSingleCricketMatchUpdated()
        {
            // Arrange.
            ClearDownCricketMatches();
            var expectedStatusCode = System.Net.HttpStatusCode.OK;

            var prereqContent = new[] {
                new CricketMatch(null, "Loperwood Park", new DateTime(2023,11,1,0,0,0), null)
            };

            var expectedContent = new[] {
                new CricketMatch(null, "Wellington ", new DateTime(2021,9,3,2,1,2), null)
            };

            List<CricketMatchCreateReturn> createdCricketMatches = new List<CricketMatchCreateReturn>();
            foreach (CricketMatch cricketMatch in prereqContent)
            {
                createdCricketMatches.Add(CreateCricketMatch(cricketMatch).Result);
            }

            var stopwatch = Stopwatch.StartNew();

            // Act.
            for (int cricketMatchIndex = 0; cricketMatchIndex < expectedContent.Length; cricketMatchIndex++)
            {
                CricketMatchCreateReturn createdCricketMatch = createdCricketMatches[cricketMatchIndex];
                CricketMatch cricketMatchData = expectedContent[cricketMatchIndex];
                
                UpdateCricketMatch(new CricketMatch(createdCricketMatch.matchId, cricketMatchData.Venue, cricketMatchData.Date, cricketMatchData.Result));
            }

            // Assert.
            for (int cricketMatchIndex = 0; cricketMatchIndex < expectedContent.Length; cricketMatchIndex++)
            { 
                await AssertCricketMatchResponseWithContentAsync(
                    stopwatch,
                    GetCricketMatch(createdCricketMatches[cricketMatchIndex].matchId),
                    expectedStatusCode,
                    expectedContent[cricketMatchIndex]);
            }
        }

        public override bool Equals(object? obj)
        {
            return obj is CricketMatchTest test;
        }

        public override int GetHashCode()
        {
            return 0;
        }
    }
}
