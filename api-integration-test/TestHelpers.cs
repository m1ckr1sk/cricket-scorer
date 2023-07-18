using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace APITest
{
    public static class TestHelpers
    {
        private const string _jsonMediaType = "application/json";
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

            Assert.Equivalent(expectedContent, responseObject);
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

        private static void AssertCommonResponseParts(Stopwatch stopwatch,
            HttpResponseMessage response, System.Net.HttpStatusCode expectedStatusCode)
        {
            Assert.Equal(expectedStatusCode, response.StatusCode);
            Assert.True(stopwatch.ElapsedMilliseconds < _expectedMaxElapsedMilliseconds);
        }

        public static StringContent GetJsonStringContent<T>(T model)
            => new(JsonSerializer.Serialize(model), Encoding.UTF8, _jsonMediaType);
    }
}
