using System.Net;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using WebApi.Models.Matches;

namespace APITest
{
    [Collection("Sequential")]
    public class CricsheetSchemaTest : IDisposable
    {
        internal record MatchCreateReturn(int MatchId);

        private readonly HttpClient _httpClient = new() { BaseAddress = new Uri("http://localhost:4000") };

        public CricsheetSchemaTest()
        {
            TestHelpers.AuthenticateAsAdminAsync(_httpClient).GetAwaiter().GetResult();
        }

        public void Dispose()
        {
            _httpClient.DeleteAsync("/match").GetAwaiter().GetResult();
        }

        [Fact]
        public async Task GivenValidCricsheetSamples_WhenCreatingMatches_ThenSchemaRoundTrips()
        {
            foreach (var samplePath in Directory.GetFiles(GetSampleDirectory("Valid"), "*.json"))
            {
                var sampleJson = await File.ReadAllTextAsync(samplePath);
                var createResponse = await _httpClient.PostAsync(
                    "/match/cricsheet",
                    new StringContent(sampleJson, Encoding.UTF8, "application/json"));

                createResponse.StatusCode.Should().Be(HttpStatusCode.OK);

                var createdMatch = (await JsonSerializer.DeserializeAsync<MatchCreateReturn>(
                    await createResponse.Content.ReadAsStreamAsync(),
                    TestJsonOptions()))!;

                var getResponse = await _httpClient.GetAsync($"/match/{createdMatch.MatchId}/cricsheet");
                getResponse.StatusCode.Should().Be(HttpStatusCode.OK);

                var expectedDocument = JsonSerializer.Deserialize<CricsheetMatchDocument>(sampleJson, TestJsonOptions());
                var actualDocument = await JsonSerializer.DeserializeAsync<CricsheetMatchDocument>(
                    await getResponse.Content.ReadAsStreamAsync(),
                    TestJsonOptions());

                actualDocument.Should().BeEquivalentTo(expectedDocument);
            }
        }

        [Fact]
        public async Task GivenExistingCricsheetMatch_WhenUpdatingSchema_ThenLatestDocumentIsReturned()
        {
            var originalJson = await File.ReadAllTextAsync(Path.Combine(GetSampleDirectory("Valid"), "club-t20-complete.json"));
            var updateJson = await File.ReadAllTextAsync(Path.Combine(GetSampleDirectory("Valid"), "club-odi-tie.json"));

            var createResponse = await _httpClient.PostAsync(
                "/match/cricsheet",
                new StringContent(originalJson, Encoding.UTF8, "application/json"));

            createResponse.EnsureSuccessStatusCode();

            var createdMatch = (await JsonSerializer.DeserializeAsync<MatchCreateReturn>(
                await createResponse.Content.ReadAsStreamAsync(),
                TestJsonOptions()))!;

            var updateResponse = await _httpClient.PutAsync(
                $"/match/{createdMatch.MatchId}/cricsheet",
                new StringContent(updateJson, Encoding.UTF8, "application/json"));

            updateResponse.StatusCode.Should().Be(HttpStatusCode.OK);

            var getResponse = await _httpClient.GetAsync($"/match/{createdMatch.MatchId}/cricsheet");
            getResponse.StatusCode.Should().Be(HttpStatusCode.OK);

            var expectedDocument = JsonSerializer.Deserialize<CricsheetMatchDocument>(updateJson, TestJsonOptions());
            var actualDocument = await JsonSerializer.DeserializeAsync<CricsheetMatchDocument>(
                await getResponse.Content.ReadAsStreamAsync(),
                TestJsonOptions());

            actualDocument.Should().BeEquivalentTo(expectedDocument);
        }

        [Fact]
        public async Task GivenInvalidCricsheetSample_WhenCreatingMatch_ThenValidationFails()
        {
            var invalidJson = await File.ReadAllTextAsync(Path.Combine(GetSampleDirectory("Invalid"), "missing-registry-entry.json"));

            var response = await _httpClient.PostAsync(
                "/match/cricsheet",
                new StringContent(invalidJson, Encoding.UTF8, "application/json"));

            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

            var errorBody = await response.Content.ReadAsStringAsync();
            var errorDocument = JsonDocument.Parse(errorBody);
            var message = errorDocument.RootElement.GetProperty("message").GetString();

            message.Should().Contain("Cricsheet validation failed");
            message.Should().Contain("info.registry.people is missing 'Away Batter'");
        }

        private static JsonSerializerOptions TestJsonOptions()
        {
            return new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            };
        }

        private static string GetSampleDirectory(string folderName)
        {
            return Path.Combine(AppContext.BaseDirectory, "Samples", "Cricsheet", folderName);
        }
    }
}
