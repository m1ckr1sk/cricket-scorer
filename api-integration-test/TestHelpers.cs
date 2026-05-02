using FluentAssertions;
using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using static APITest.CricketMatchTest;

namespace APITest
{
    public static class TestHelpers
    {
        private sealed record LoginResponse(string Token, string Username, string Role, DateTime ExpiresAtUtc);

        public const string _jsonMediaType = "application/json";
        private const int _expectedMaxElapsedMilliseconds = 100000;
        private static readonly JsonSerializerOptions _jsonSerializerOptions = new() {
            
            PropertyNameCaseInsensitive = true 
        };

        public static async Task AssertResponseWithContentAsync<T>(
            Stopwatch stopwatch,
            HttpResponseMessage response,
            System.Net.HttpStatusCode expectedStatusCode,
            T expectedContent)
        {
            AssertCommonResponseParts(stopwatch, response, expectedStatusCode);
            Assert.Equal(_jsonMediaType, response.Content.Headers.ContentType?.MediaType);
            var responseObject = await JsonSerializer.DeserializeAsync<T?>(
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
            //Assert.Equivalent(expectedContent, responseObject);
        }

        public static async Task AssertResponseWithEmptyArray(
            Stopwatch stopwatch,
            HttpResponseMessage response,
            System.Net.HttpStatusCode expectedStatusCode)
        {
            AssertCommonResponseParts(stopwatch, response, expectedStatusCode);
            Assert.Equal(_jsonMediaType, response.Content.Headers.ContentType?.MediaType);
            var responseString = await response.Content.ReadAsStringAsync();

            Assert.Equivalent("[]", responseString);
        }

        public static void AssertCommonResponseParts(Stopwatch stopwatch,
            HttpResponseMessage response, System.Net.HttpStatusCode expectedStatusCode)
        {
            Assert.Equal(expectedStatusCode, response.StatusCode);
            Assert.True(stopwatch.ElapsedMilliseconds < _expectedMaxElapsedMilliseconds);
        }

        public static StringContent GetJsonStringContent<T>(T model)
            => new(JsonSerializer.Serialize(model), Encoding.UTF8, _jsonMediaType);

        public static Task AuthenticateAsAdminAsync(HttpClient client)
            => AuthenticateAsync(client, "admin", "admin123!");

        public static Task AuthenticateAsScorerAsync(HttpClient client)
            => AuthenticateAsync(client, "scorer", "scorer123!");

        public static async Task AuthenticateAsync(HttpClient client, string username, string password)
        {
            var response = await client.PostAsync(
                "/auth/login",
                GetJsonStringContent(new { username, password }));

            response.EnsureSuccessStatusCode();

            var loginResponse = await JsonSerializer.DeserializeAsync<LoginResponse>(
                await response.Content.ReadAsStreamAsync(),
                _jsonSerializerOptions);

            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", loginResponse!.Token);
        }
    }
}
