using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace APITest
{
    public class UniversityAPITest : IDisposable
    {
        internal record University(
            string Country, 
            string Name, 
            string? stateProvince,

            [property:JsonPropertyName("alpha_two_code")]
            string alphaTwoCode, 

            string[] domains,

            [property:JsonPropertyName("web_pages")]
            string[] webPages);
        private readonly HttpClient _httpClient = new() { BaseAddress = new Uri("http://universities.hipolabs.com") };

        public void Dispose()
        {
            _httpClient.DeleteAsync("/state").GetAwaiter().GetResult();
        }

       

        [Fact]
        public async void GivenSearchCriteriaForAUniversity_WhenCallingSearch_ThenUniversityIsReturned()
        {
            // Arrange.
            var expectedStatusCode = System.Net.HttpStatusCode.OK;
            string[] domains = { "bournemouth.ac.uk" };
            string[] webPages = { "http://www.bournemouth.ac.uk/" };
            var expectedContent = new[]
            {
                new University("United Kingdom", "Bournemouth University", null, "GB", domains, webPages)
            };
            var stopwatch = Stopwatch.StartNew();
            // Act.
            var response = await _httpClient.GetAsync("/search?name=Bourne&country=United Kingdom");
            // Assert.
            await TestHelpers.AssertResponseWithContentAsync(
                stopwatch, 
                response, 
                expectedStatusCode, 
                expectedContent);
        }

        [Fact]
        public async void GivenSearchCriteriaForAUniversity_WhenCallingSearch_ThenUniversityIsReturnedMismatched()
        {
            // Arrange.
            var expectedStatusCode = System.Net.HttpStatusCode.OK;
            string[] domains = { "bournemouth.ac.uk" };
            string[] webPages = { "http://www.bournemouth.ac.uk/" };
            var expectedContent = new[]
            {
                new University("United Kingdom", "Bournemouth University", null, "GB", domains, webPages)
            };
            var stopwatch = Stopwatch.StartNew();
            // Act.
            var response = await _httpClient.GetAsync("/search?name=Bourne&country=United Kingdom");
            // Assert.
            await TestHelpers.AssertResponseWithContentAsync(
                stopwatch,
                response,
                expectedStatusCode,
                expectedContent);
        }
    }
}