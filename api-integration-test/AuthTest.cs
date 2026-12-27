using System.Net;
using System.Text.Json;
using FluentAssertions;

namespace APITest
{
    [Collection("Sequential")]
    public class AuthTest : IDisposable
    {
        private sealed record ClubCreateResponse(int ClubId);

        private readonly HttpClient _adminClient = new() { BaseAddress = new Uri("http://localhost:4000") };

        public AuthTest()
        {
            TestHelpers.AuthenticateAsAdminAsync(_adminClient).GetAwaiter().GetResult();
        }

        public void Dispose()
        {
            _adminClient.DeleteAsync("/club").GetAwaiter().GetResult();
        }

        [Fact]
        public async Task GivenValidCredentials_WhenLoggingIn_ThenBearerTokenIsReturned()
        {
            using var httpClient = new HttpClient { BaseAddress = new Uri("http://localhost:4000") };

            var response = await httpClient.PostAsync(
                "/auth/login",
                TestHelpers.GetJsonStringContent(new { username = "admin", password = "admin123!" }));

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var responseBody = await response.Content.ReadAsStringAsync();
            responseBody.Should().Contain("token");
            responseBody.Should().Contain("admin");
        }

        [Fact]
        public async Task GivenRepeatedFailedLogins_WhenTheAccountLimitIsReached_ThenOnlyThatAccountIsBlocked()
        {
            using var httpClient = new HttpClient { BaseAddress = new Uri("http://localhost:4000") };
            var username = $"unknown-{Guid.NewGuid()}";

            for (var attempt = 0; attempt < 10; attempt++)
            {
                var failed = await httpClient.PostAsync("/auth/login", TestHelpers.GetJsonStringContent(new { username, password = "wrong" }));
                failed.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            }

            var blocked = await httpClient.PostAsync("/auth/login", TestHelpers.GetJsonStringContent(new { username, password = "wrong" }));
            blocked.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
            (await blocked.Content.ReadAsStringAsync()).Should().Contain("Too many failed sign-in attempts");

            await TestHelpers.AuthenticateAsScorerAsync(httpClient);
        }

        [Theory]
        [InlineData("wrong", "a-much-longer-password", "current password is not correct")]
        [InlineData("scorer123!", "short", "12 to 72 characters")]
        [InlineData("scorer123!", "éééééééééééééééééééééééééééééééééééééé", "too long")]
        public async Task GivenABadRequest_WhenChangingPassword_ThenItIsRejectedAndTheOldPasswordStillWorks(string current, string next, string message)
        {
            using var httpClient = new HttpClient { BaseAddress = new Uri("http://localhost:4000") };
            await TestHelpers.AuthenticateAsScorerAsync(httpClient);

            var response = await httpClient.PostAsync("/auth/password", TestHelpers.GetJsonStringContent(new { currentPassword = current, newPassword = next }));

            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await response.Content.ReadAsStringAsync()).Should().Contain(message);
            await TestHelpers.AuthenticateAsScorerAsync(httpClient);
        }

        [Fact]
        public async Task GivenAnonymousUser_WhenChangingPassword_ThenRequestIsRejected()
        {
            using var httpClient = new HttpClient { BaseAddress = new Uri("http://localhost:4000") };

            var response = await httpClient.PostAsync("/auth/password", TestHelpers.GetJsonStringContent(new { currentPassword = "admin123!", newPassword = "a-much-longer-password" }));

            response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        [Fact]
        public async Task GivenAnonymousUser_WhenPostingClub_ThenRequestIsRejected()
        {
            using var httpClient = new HttpClient { BaseAddress = new Uri("http://localhost:4000") };

            var response = await httpClient.PostAsync(
                "/club",
                TestHelpers.GetJsonStringContent(new { name = "Blocked Club" }));

            response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        [Fact]
        public async Task GivenScorerRole_WhenDeletingClub_ThenRequestIsForbidden()
        {
            using var scorerClient = new HttpClient { BaseAddress = new Uri("http://localhost:4000") };

            await TestHelpers.AuthenticateAsScorerAsync(scorerClient);

            var createResponse = await _adminClient.PostAsync(
                "/club",
                TestHelpers.GetJsonStringContent(new { name = "Delete Guard Club" }));
            createResponse.EnsureSuccessStatusCode();

            var createdClub = (await JsonSerializer.DeserializeAsync<ClubCreateResponse>(
                await createResponse.Content.ReadAsStreamAsync()))!;

            var scorerDeleteResponse = await scorerClient.DeleteAsync($"/club/{createdClub.ClubId}");

            scorerDeleteResponse.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }
    }
}
