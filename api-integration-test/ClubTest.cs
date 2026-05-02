using FluentAssertions;
using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace APITest
{
    [Collection("Sequential")]
    public class ClubTest : IDisposable
    {
        internal record Club(
            int? Id,
            string Name);

        internal record ClubCreateReturn(
            int clubId);

        private readonly HttpClient _httpClient = new() { BaseAddress = new Uri("http://localhost:4000") };
        private static readonly JsonSerializerOptions _jsonSerializerOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        public ClubTest()
        {
            TestHelpers.AuthenticateAsAdminAsync(_httpClient).GetAwaiter().GetResult();
        }

        public void Dispose()
        {
            _httpClient.DeleteAsync("/club").GetAwaiter().GetResult();
        }

        private void ClearDownClubs()
        {
            _httpClient.DeleteAsync("/club").GetAwaiter().GetResult();
        }

        private void UpdateClub(Club club)
        {
            using StringContent jsonContent = new(
                JsonSerializer.Serialize(club),
                Encoding.UTF8,
                "application/json");
            _httpClient.PutAsync($"/club/{club.Id}", jsonContent).GetAwaiter().GetResult();
        }

        private HttpResponseMessage? GetAllClubs()
        {
            return _httpClient.GetAsync("/club").GetAwaiter().GetResult();
        }

        private Task<ClubCreateReturn> CreateClub(Club club)
        {
            using StringContent jsonContent = new(
                JsonSerializer.Serialize(club),
                Encoding.UTF8,
                "application/json");

            var response = _httpClient.PostAsync("/club", jsonContent).GetAwaiter().GetResult();
            var responseObject = JsonSerializer.Deserialize<ClubCreateReturn?>(
                response.Content.ReadAsStream(), _jsonSerializerOptions);

            return Task.FromResult<ClubCreateReturn>(responseObject);
        }

        private void DeleteClub(int id)
        {
            _httpClient.DeleteAsync($"/club/{id}").GetAwaiter().GetResult();
        }

        [Fact]
        public async Task GivenEmptyClubList_WhenCallingClub_ThenEmptyListReturned()
        {
            ClearDownClubs();
            var expectedStatusCode = System.Net.HttpStatusCode.OK;
            var stopwatch = Stopwatch.StartNew();
            var response = await _httpClient.GetAsync("/club");

            await TestHelpers.AssertResponseWithEmptyArray(stopwatch, response, expectedStatusCode);
        }

        [Fact]
        public void GivenClubList_WhenCallingDeleteClub_ThenDeletedClubNotReturned()
        {
            ClearDownClubs();
            var expectedStatusCode = System.Net.HttpStatusCode.OK;

            var preReqContent = new[] {
                new Club(0,"North County CC"),
                new Club(0,"Coastal District CC")
            };

            var expectedContent = new[] {
                new Club(0,"Coastal District CC")
            };

            var clubToDelete = CreateClub(preReqContent[0]).Result;
            foreach (var club in preReqContent.Skip(1))
            {
                CreateClub(club).Wait();
            }

            DeleteClub(clubToDelete.clubId);

            var stopwatch = Stopwatch.StartNew();

            _ = TestHelpers.AssertResponseWithContentAsync(
                stopwatch,
                GetAllClubs(),
                expectedStatusCode,
                expectedContent);
        }
    }
}
