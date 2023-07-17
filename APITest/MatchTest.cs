using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace APITest
{
    [Collection("Sequential")]
    public class MatchTest : IDisposable
    {
        internal record Match(
            int Id,
            string Venue,
            DateTime Date,
            string? Result);

        private readonly HttpClient _httpClient = new() { BaseAddress = new Uri("http://localhost:4000") };

        public void Dispose()
        {
            _httpClient.DeleteAsync("/match").GetAwaiter().GetResult();
        }

        private void ClearDownMatches()
        {
            _httpClient.DeleteAsync("/match").GetAwaiter().GetResult();
        }

        private void CreateMatch(Match match)
        {
            using StringContent jsonContent = new(
                JsonSerializer.Serialize(match),
                Encoding.UTF8,
                "application/json");

            _httpClient.PostAsync("/match", jsonContent).GetAwaiter().GetResult();
        }

        [Fact]
        public async void GivenEmptyMatchList_WhenCallingMatch_ThenEmptyListReturned()
        {
            // Arrange.
            ClearDownMatches();
            var expectedStatusCode = System.Net.HttpStatusCode.OK;
            Match[] expectedContent = Array.Empty<Match>();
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
        public async void GivenSingleMatchList_WhenCallingMatch_ThenSingleMatchReturned()
        {
            // Arrange.
            ClearDownMatches();
            var expectedStatusCode = System.Net.HttpStatusCode.OK;

            var expectedContent = new[] {
                new Match(0,"Loperwood Park", new DateTime(2023,11,1,0,0,0), null)
            };

            foreach( Match match in expectedContent )
            {
                CreateMatch(match);
            }
            
            var stopwatch = Stopwatch.StartNew();
            // Act.
            var response = await _httpClient.GetAsync("/match");
            // Assert.
            await TestHelpers.AssertResponseWithContentAsync(
                stopwatch,
                response,
                expectedStatusCode,
                expectedContent);
        }
    }
}