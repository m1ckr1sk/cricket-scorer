using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using FluentAssertions;
using WebApi.Models.Analytics;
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
            // An import creates these too, and other tests expect to start without any.
            _httpClient.DeleteAsync("/team").GetAwaiter().GetResult();
            _httpClient.DeleteAsync("/player").GetAwaiter().GetResult();
            _httpClient.DeleteAsync("/club").GetAwaiter().GetResult();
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

        [Theory]
        [InlineData(0, HttpStatusCode.OK)]
        [InlineData(1, HttpStatusCode.RequestEntityTooLarge)]
        public async Task GivenALargeDocument_WhenCreatingAMatch_ThenItIsAcceptedUpToTheLimit(int bytesOverLimit, HttpStatusCode expected)
        {
            var document = JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(GetSampleDirectory("Valid"), "club-t20-complete.json")))!;
            document["meta"]!["padding"] = "";
            var padding = 5 * 1024 * 1024 + bytesOverLimit - Encoding.UTF8.GetByteCount(document.ToJsonString());
            document["meta"]!["padding"] = new string('x', padding);

            using var request = new HttpRequestMessage(HttpMethod.Post, "/match/cricsheet")
            {
                Content = new StringContent(document.ToJsonString(), Encoding.UTF8, "application/json")
            };
            // Waits for the server to agree before sending. It closes the connection when it refuses,
            // which would otherwise cut off the upload, sometimes before the answer is read.
            request.Headers.ExpectContinue = true;
            var response = await _httpClient.SendAsync(request);

            response.StatusCode.Should().Be(expected);
            if (expected != HttpStatusCode.OK)
                (await response.Content.ReadAsStringAsync()).Should().Contain("That is too large to send.");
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
        public async Task GivenCricsheetSampleWithNumericEventGroup_WhenCreatingMatch_ThenSchemaRoundTrips()
        {
            var sampleJson = await File.ReadAllTextAsync(Path.Combine(GetSampleDirectory("Valid"), "club-t20-complete.json"));
            var sampleDocument = JsonNode.Parse(sampleJson)!.AsObject();
            sampleDocument["info"]!["event"]!["group"] = 1;

            var createResponse = await _httpClient.PostAsync(
                "/match/cricsheet",
                new StringContent(sampleDocument.ToJsonString(), Encoding.UTF8, "application/json"));

            createResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        [Fact]
        public async Task GivenCricsheetSampleWithNumericSeason_WhenCreatingMatch_ThenSchemaRoundTrips()
        {
            var sampleJson = await File.ReadAllTextAsync(Path.Combine(GetSampleDirectory("Valid"), "club-t20-complete.json"));
            var sampleDocument = JsonNode.Parse(sampleJson)!.AsObject();
            sampleDocument["info"]!["season"] = 2026;

            var createResponse = await _httpClient.PostAsync(
                "/match/cricsheet",
                new StringContent(sampleDocument.ToJsonString(), Encoding.UTF8, "application/json"));

            createResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        [Fact]
        public async Task GivenCricsheetSampleWithLegacyVersionAndRegistryIds_WhenCreatingMatch_ThenSchemaRoundTrips()
        {
            var sampleJson = await File.ReadAllTextAsync(Path.Combine(GetSampleDirectory("Valid"), "club-t20-complete.json"));
            var sampleDocument = JsonNode.Parse(sampleJson)!.AsObject();
            sampleDocument["meta"]!["data_version"] = "1.0.0";

            var people = sampleDocument["info"]!["registry"]!["people"]!.AsObject();
            foreach (var person in people.ToList())
            {
                people[person.Key] = "1a2b3c4d";
            }

            var createResponse = await _httpClient.PostAsync(
                "/match/cricsheet",
                new StringContent(sampleDocument.ToJsonString(), Encoding.UTF8, "application/json"));

            createResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        [Fact]
        public async Task GivenImportedCricsheetMatch_WhenRequestingSummary_ThenInningsAreBuiltFromCricsheetDocument()
        {
            var sampleJson = await File.ReadAllTextAsync(Path.Combine(GetSampleDirectory("Valid"), "club-t20-complete.json"));

            var createResponse = await _httpClient.PostAsync(
                "/match/cricsheet",
                new StringContent(sampleJson, Encoding.UTF8, "application/json"));

            createResponse.StatusCode.Should().Be(HttpStatusCode.OK);

            var createdMatch = (await JsonSerializer.DeserializeAsync<MatchCreateReturn>(
                await createResponse.Content.ReadAsStreamAsync(),
                TestJsonOptions()))!;

            var summaryResponse = await _httpClient.GetAsync($"/match/{createdMatch.MatchId}/summary");
            summaryResponse.StatusCode.Should().Be(HttpStatusCode.OK);

            var summary = await JsonSerializer.DeserializeAsync<MatchSummaryResponse>(
                await summaryResponse.Content.ReadAsStreamAsync(),
                TestJsonOptions());

            summary.Should().NotBeNull();
            summary!.Innings.Should().HaveCountGreaterThan(0);
            summary.Innings[0].BattingScorecard.Should().NotBeEmpty();
        }

        [Fact]
        public async Task GivenImportedCricsheetMatch_WhenRequestingSetupAndAnalytics_ThenPlayersAndStatsMatchSample()
        {
            var sampleJson = await File.ReadAllTextAsync(Path.Combine(GetSampleDirectory("Valid"), "club-t20-complete.json"));
            var matchId = await CreateCricsheetMatchAsync(sampleJson);

            var setupResponse = await _httpClient.GetAsync($"/match/{matchId}/setup");
            setupResponse.StatusCode.Should().Be(HttpStatusCode.OK);
            var setup = await JsonSerializer.DeserializeAsync<SetupResponse>(
                await setupResponse.Content.ReadAsStreamAsync(),
                TestJsonOptions());

            setup.Should().NotBeNull();
            setup!.HomeTeamSelections.Should().HaveCount(2);
            setup.AwayTeamSelections.Should().HaveCount(2);
            setup.HomeTeamSelections.Select(selection => selection.PlayerName)
                .Should().BeEquivalentTo(["Home Batter", "Home Partner"]);
            setup.AwayTeamSelections.Select(selection => selection.PlayerName)
                .Should().BeEquivalentTo(["Away Batter", "Away Partner"]);
            setup.HomeTeamSelections.Should().OnlyContain(selection => selection.IsPlayingXi);
            setup.AwayTeamSelections.Should().OnlyContain(selection => selection.IsPlayingXi);

            var homePlayerIds = setup.HomeTeamSelections.Select(selection => selection.PlayerId).ToHashSet();
            var awayPlayerIds = setup.AwayTeamSelections.Select(selection => selection.PlayerId).ToHashSet();

            var summaryResponse = await _httpClient.GetAsync($"/match/{matchId}/summary");
            summaryResponse.StatusCode.Should().Be(HttpStatusCode.OK);
            var summary = await JsonSerializer.DeserializeAsync<MatchSummaryResponse>(
                await summaryResponse.Content.ReadAsStreamAsync(),
                TestJsonOptions());

            summary.Should().NotBeNull();
            summary!.Innings.Should().HaveCount(2);
            summary.Innings[0].BattingScorecard.Should().OnlyContain(batter => homePlayerIds.Contains(batter.PlayerId));
            summary.Innings[0].BowlingScorecard.Should().OnlyContain(bowler => awayPlayerIds.Contains(bowler.PlayerId));
            summary.Innings[1].BattingScorecard.Should().OnlyContain(batter => awayPlayerIds.Contains(batter.PlayerId));
            summary.Innings[1].BowlingScorecard.Should().OnlyContain(bowler => homePlayerIds.Contains(bowler.PlayerId));

            var analyticsResponse = await _httpClient.GetAsync("/analytics/players");
            analyticsResponse.StatusCode.Should().Be(HttpStatusCode.OK);
            var analytics = await JsonSerializer.DeserializeAsync<PlayerAnalyticsResponse>(
                await analyticsResponse.Content.ReadAsStreamAsync(),
                TestJsonOptions());

            analytics.Should().NotBeNull();

            var awayBatter = analytics!.Batting.Single(player => player.PlayerName == "Away Batter");
            awayBatter.TotalRuns.Should().Be(4);
            awayBatter.BallsFaced.Should().Be(1);
            awayBatter.ClubName.Should().Be("Surrey CC");

            var homeBatter = analytics.Batting.Single(player => player.PlayerName == "Home Batter");
            homeBatter.TotalRuns.Should().Be(1);
            homeBatter.BallsFaced.Should().Be(1);
            homeBatter.ClubName.Should().Be("Hampshire CC");

            var homePartner = analytics.Batting.Single(player => player.PlayerName == "Home Partner");
            homePartner.TotalRuns.Should().Be(0);
            homePartner.Innings.Should().Be(1);
            homePartner.ClubName.Should().Be("Hampshire CC");

            var awayPartnerBowler = analytics.Bowling.Single(player => player.PlayerName == "Away Partner");
            awayPartnerBowler.Wickets.Should().Be(1);
            awayPartnerBowler.RunsConceded.Should().Be(0);
            awayPartnerBowler.ClubName.Should().Be("Surrey CC");

            var awayBatterBowler = analytics.Bowling.Single(player => player.PlayerName == "Away Batter");
            awayBatterBowler.Wickets.Should().Be(0);
            awayBatterBowler.RunsConceded.Should().Be(2);
            awayBatterBowler.ClubName.Should().Be("Surrey CC");

            // Statistics are kept between requests, so check that a change to the data replaces them.
            var player = await _httpClient.GetFromJsonAsync<JsonObject>($"/player/{homePlayerIds.First()}");
            var clubId = (int)player!["clubId"]!;
            (await _httpClient.PutAsJsonAsync($"/club/{clubId}", new { name = "Renamed CC" })).EnsureSuccessStatusCode();
            var renamed = await _httpClient.GetFromJsonAsync<PlayerAnalyticsResponse>("/analytics/players", TestJsonOptions());
            renamed!.Batting.Single(batter => batter.PlayerName == "Home Batter").ClubName.Should().Be("Renamed CC");

            (await _httpClient.DeleteAsync($"/match/{matchId}")).EnsureSuccessStatusCode();
            var emptied = await _httpClient.GetFromJsonAsync<PlayerAnalyticsResponse>("/analytics/players", TestJsonOptions());
            emptied!.Batting.Should().NotContain(batter => batter.PlayerName == "Home Batter");
        }

        [Fact]
        public async Task GivenLongNames_WhenImporting_ThenTheMatchNameIsShortenedAndNamesThatCannotFitAreRefused()
        {
            var sampleJson = await File.ReadAllTextAsync(Path.Combine(GetSampleDirectory("Valid"), "club-t20-complete.json"));

            var longEvent = JsonNode.Parse(sampleJson)!.AsObject();
            longEvent["info"]!["event"] = new JsonObject { ["name"] = new string('e', 150) };
            var matchId = await CreateCricsheetMatchAsync(longEvent.ToJsonString());
            var match = await _httpClient.GetFromJsonAsync<JsonObject>($"/match/{matchId}");
            ((string)match!["name"]!).Should().HaveLength(100).And.StartWith("Hampshire CC vs Surrey CC - e").And.EndWith("...");

            foreach (var (field, value) in new (string, JsonNode)[]
            {
                ("venue", new string('v', 101)),
                ("match_type", new string('t', 21)),
                ("toss", new JsonObject { ["winner"] = "Surrey CC", ["decision"] = "banana" })
            })
            {
                var document = JsonNode.Parse(sampleJson)!.AsObject();
                document["info"]![field] = value;
                using var content = new StringContent(document.ToJsonString(), Encoding.UTF8, "application/json");
                var response = await _httpClient.PostAsync("/match/cricsheet", content);
                response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
                (await response.Content.ReadAsStringAsync()).Should().Contain($"info.{field}");
            }

            var longPlayer = JsonNode.Parse(sampleJson)!.AsObject();
            ReplacePlayerName(longPlayer, "Home Batter", new string('p', 101));
            using var playerContent = new StringContent(longPlayer.ToJsonString(), Encoding.UTF8, "application/json");
            (await _httpClient.PostAsync("/match/cricsheet", playerContent)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        [Fact]
        public async Task GivenImportedCricsheetWithSimilarPlayerNames_WhenRequestingAnalytics_ThenStatsDoNotCrossContaminate()
        {
            var sampleJson = await File.ReadAllTextAsync(Path.Combine(GetSampleDirectory("Valid"), "club-t20-complete.json"));
            var sampleDocument = JsonNode.Parse(sampleJson)!.AsObject();

            ReplacePlayerName(sampleDocument, "Home Batter", "Alex Stone");
            ReplacePlayerName(sampleDocument, "Away Batter", "Alex Stokes");
            sampleDocument["info"]!["player_of_match"] = new JsonArray("Alex Stokes");

            await CreateCricsheetMatchAsync(sampleDocument.ToJsonString());

            var analyticsResponse = await _httpClient.GetAsync("/analytics/players");
            analyticsResponse.StatusCode.Should().Be(HttpStatusCode.OK);
            var analytics = await JsonSerializer.DeserializeAsync<PlayerAnalyticsResponse>(
                await analyticsResponse.Content.ReadAsStreamAsync(),
                TestJsonOptions());

            analytics.Should().NotBeNull();

            var alexStone = analytics!.Batting.Single(player => player.PlayerName == "Alex Stone");
            alexStone.TotalRuns.Should().Be(1);
            alexStone.ClubName.Should().Be("Hampshire CC");

            var alexStokes = analytics.Batting.Single(player => player.PlayerName == "Alex Stokes");
            alexStokes.TotalRuns.Should().Be(4);
            alexStokes.ClubName.Should().Be("Surrey CC");

            analytics.Batting.Should().OnlyContain(player =>
                (player.PlayerName != "Alex Stone" && player.PlayerName != "Alex Stokes")
                || (player.PlayerName == "Alex Stone" && player.ClubName == "Hampshire CC")
                || (player.PlayerName == "Alex Stokes" && player.ClubName == "Surrey CC"));
        }

        [Fact]
        public async Task GivenImportedEightBallOvers_WhenRequestingSummaryAndAnalytics_ThenBowlingUsesTheMatchOverLength()
        {
            var sampleJson = await File.ReadAllTextAsync(Path.Combine(GetSampleDirectory("Valid"), "club-t20-complete.json"));
            var document = JsonNode.Parse(sampleJson)!.AsObject();
            document["info"]!["balls_per_over"] = 8;

            // One eight-ball maiden with a wicket on the last ball.
            var deliveries = new JsonArray();
            for (var ball = 1; ball <= 8; ball++)
            {
                var delivery = JsonNode.Parse(
                    """{"batter":"Home Batter","bowler":"Away Batter","non_striker":"Home Partner","runs":{"batter":0,"extras":0,"total":0}}""")!.AsObject();
                if (ball == 8)
                    delivery["wickets"] = JsonNode.Parse("""[{"kind":"bowled","player_out":"Home Batter"}]""");
                deliveries.Add(delivery);
            }

            var homeInnings = document["innings"]!.AsArray().Single(innings =>
                innings!["overs"]![0]!["deliveries"]![0]!["batter"]!.GetValue<string>().StartsWith("Home"))!;
            homeInnings["overs"] = new JsonArray(new JsonObject { ["over"] = 0, ["deliveries"] = deliveries });

            var matchId = await CreateCricsheetMatchAsync(document.ToJsonString());

            var summary = JsonSerializer.Deserialize<MatchSummaryResponse>(
                await _httpClient.GetStringAsync($"/match/{matchId}/summary"), TestJsonOptions())!;
            var innings = summary.Innings.Single(entry => entry.BowlingScorecard.Any(bowler => bowler.PlayerName == "Away Batter"));
            innings.Overs.Should().Be("1.0");
            innings.BallsPerOver.Should().Be(8);
            innings.FallOfWickets.Single().Over.Should().Be("0.8");
            innings.BowlingScorecard.Single().Maidens.Should().Be(1);

            var analytics = JsonSerializer.Deserialize<PlayerAnalyticsResponse>(
                await _httpClient.GetStringAsync("/analytics/players"), TestJsonOptions())!;
            var bowler = analytics.Bowling.Single(player => player.PlayerName == "Away Batter");
            bowler.Overs.Should().Be("1.0");
            bowler.Maidens.Should().Be(1);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task GivenImportedRetiredHurt_WhenRequestingSummary_ThenItIsNotAWicket(bool resumes)
        {
            var sampleJson = await File.ReadAllTextAsync(Path.Combine(GetSampleDirectory("Valid"), "club-t20-complete.json"));
            var document = JsonNode.Parse(sampleJson)!.AsObject();
            const string ball = """{"batter":"Home Batter","bowler":"Away Batter","non_striker":"Home Partner","runs":{"batter":0,"extras":0,"total":0}}""";
            var retirement = JsonNode.Parse(ball)!.AsObject();
            retirement["wickets"] = JsonNode.Parse("""[{"kind":"retired hurt","player_out":"Home Batter"}]""");
            var deliveries = new JsonArray(retirement);
            if (resumes)
                deliveries.Add(JsonNode.Parse(ball));

            var homeInnings = document["innings"]!.AsArray().Single(innings =>
                innings!["overs"]![0]!["deliveries"]![0]!["batter"]!.GetValue<string>().StartsWith("Home"))!;
            homeInnings["overs"] = new JsonArray(new JsonObject { ["over"] = 0, ["deliveries"] = deliveries });

            var matchId = await CreateCricsheetMatchAsync(document.ToJsonString());
            var summary = JsonSerializer.Deserialize<MatchSummaryResponse>(
                await _httpClient.GetStringAsync($"/match/{matchId}/summary"), TestJsonOptions())!;

            var innings = summary.Innings.Single(entry => entry.BowlingScorecard.Any(bowler => bowler.PlayerName == "Away Batter"));
            innings.Wickets.Should().Be(0);
            innings.FallOfWickets.Should().BeEmpty();
            var batter = innings.BattingScorecard.Single(entry => entry.PlayerName == "Home Batter");
            batter.IsOut.Should().BeFalse();
            batter.Dismissal.Should().Be(resumes ? null : "retired hurt");
        }

        [Theory]
        [InlineData("1.2.0")]
        [InlineData("1.3.0")]
        [InlineData("1.9.0")]
        public async Task GivenNewerCricsheetVersion_WhenImportingAndReadingBack_ThenEveryFieldIsKept(string version)
        {
            var document = await LoadSampleVersion(version, withActualDelivery: true);
            var info = document["info"]!;
            info["registry"]!["venues"] = new JsonObject { ["Loperwood Park"] = "441641a6" };
            info["match_type_number"] = 3301;
            var innings = document["innings"]![0]!;
            innings["target"] = JsonNode.Parse("""{"overs":12.3,"runs":80}""");
            innings["powerplays"] = JsonNode.Parse("""[{"from":0.1,"to":5.6,"type":"mandatory"}]""");
            innings["overs"]![0]!["deliveries"]![0]!["review"] =
                JsonNode.Parse("""{"batter":"Home Batter","by":"Surrey CC","decision":"struck down"}""");

            var matchId = await CreateCricsheetMatchAsync(document.ToJsonString());
            var saved = JsonNode.Parse(await _httpClient.GetStringAsync($"/match/{matchId}/cricsheet"))!;

            AssertContains(saved, document, "$");
        }

        [Theory]
        [InlineData("1.1.0", HttpStatusCode.OK, "matchId")]
        [InlineData("1.2.0", HttpStatusCode.BadRequest, "without actual_delivery")]
        [InlineData("2.0.0", HttpStatusCode.BadRequest, "must be a 1.x version")]
        [InlineData("1.3", HttpStatusCode.BadRequest, "must be a 1.x version")]
        public async Task GivenCricsheetVersion_WhenActualDeliveryIsMissing_ThenOnlyOlderVersionsAreAccepted(
            string version, HttpStatusCode expectedStatus, string expectedMessage)
        {
            var document = await LoadSampleVersion(version, withActualDelivery: false);

            var response = await _httpClient.PostAsync(
                "/match/cricsheet", new StringContent(document.ToJsonString(), Encoding.UTF8, "application/json"));

            response.StatusCode.Should().Be(expectedStatus);
            (await response.Content.ReadAsStringAsync()).Should().Contain(expectedMessage);
        }

        [Fact]
        public async Task GivenCatchByUnnamedSubstitute_WhenImported_ThenTheScorecardSaysSub()
        {
            var document = await LoadSampleVersion("1.3.0", withActualDelivery: true);
            var delivery = document["innings"]![0]!["overs"]![0]!["deliveries"]![0]!;
            var batter = delivery["batter"]!.GetValue<string>();
            var bowler = delivery["bowler"]!.GetValue<string>();
            delivery["wickets"] = new JsonArray(new JsonObject
            {
                ["kind"] = "caught",
                ["player_out"] = batter,
                ["fielders"] = JsonNode.Parse("""[{"substitute":true}]""")
            });

            var matchId = await CreateCricsheetMatchAsync(document.ToJsonString());
            var summary = JsonSerializer.Deserialize<MatchSummaryResponse>(
                await _httpClient.GetStringAsync($"/match/{matchId}/summary"), TestJsonOptions())!;

            summary.Innings[0].BattingScorecard.Single(entry => entry.PlayerName == batter)
                .Dismissal.Should().Be($"c sub b {bowler}");
        }

        private static async Task<JsonObject> LoadSampleVersion(string version, bool withActualDelivery)
        {
            var sampleJson = await File.ReadAllTextAsync(Path.Combine(GetSampleDirectory("Valid"), "club-t20-complete.json"));
            var document = JsonNode.Parse(sampleJson)!.AsObject();
            document["meta"]!["data_version"] = version;

            if (withActualDelivery)
            {
                foreach (var over in document["innings"]!.AsArray().SelectMany(innings => innings!["overs"]!.AsArray()))
                {
                    var ball = 0;
                    foreach (var delivery in over!["deliveries"]!.AsArray())
                        delivery!["actual_delivery"] = $"{over["over"]}.{++ball}";
                }
            }

            return document;
        }

        /// <summary>Everything in the original must be in the saved copy, which may also have empty defaults.</summary>
        private static void AssertContains(JsonNode? saved, JsonNode? original, string path)
        {
            saved.Should().NotBeNull($"{path} was in the imported file");
            if (original is JsonObject fields)
            {
                foreach (var field in fields)
                    AssertContains(saved![field.Key], field.Value, $"{path}.{field.Key}");
            }
            else if (original is JsonArray items)
            {
                saved!.AsArray().Should().HaveCount(items.Count, path);
                for (var index = 0; index < items.Count; index++)
                    AssertContains(saved![index], items[index], $"{path}[{index}]");
            }
            else
            {
                JsonNode.DeepEquals(saved, original).Should().BeTrue($"{path} should be kept as {original}");
            }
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

        private async Task<int> CreateCricsheetMatchAsync(string sampleJson)
        {
            var createResponse = await _httpClient.PostAsync(
                "/match/cricsheet",
                new StringContent(sampleJson, Encoding.UTF8, "application/json"));

            createResponse.StatusCode.Should().Be(HttpStatusCode.OK);

            var createdMatch = (await JsonSerializer.DeserializeAsync<MatchCreateReturn>(
                await createResponse.Content.ReadAsStreamAsync(),
                TestJsonOptions()))!;

            return createdMatch.MatchId;
        }

        private static void ReplacePlayerName(JsonObject document, string oldName, string newName)
        {
            var people = document["info"]!["registry"]!["people"]!.AsObject();
            var registryId = people[oldName];
            people.Remove(oldName);
            people[newName] = registryId;

            var players = document["info"]!["players"]!.AsObject();
            foreach (var team in players)
            {
                var playerList = team.Value!.AsArray();
                for (var index = 0; index < playerList.Count; index++)
                {
                    if (string.Equals(playerList[index]?.GetValue<string>(), oldName, StringComparison.Ordinal))
                        playerList[index] = newName;
                }
            }

            var innings = document["innings"]!.AsArray();
            foreach (var inningsEntry in innings)
            {
                foreach (var over in inningsEntry!["overs"]!.AsArray())
                {
                    foreach (var delivery in over!["deliveries"]!.AsArray())
                    {
                        ReplaceValueIfMatch(delivery!.AsObject(), "batter", oldName, newName);
                        ReplaceValueIfMatch(delivery.AsObject(), "bowler", oldName, newName);
                        ReplaceValueIfMatch(delivery.AsObject(), "non_striker", oldName, newName);

                        var wickets = delivery["wickets"]?.AsArray() ?? new JsonArray();
                        foreach (var wicket in wickets)
                        {
                            ReplaceValueIfMatch(wicket!.AsObject(), "player_out", oldName, newName);
                            var fielders = wicket["fielders"]?.AsArray() ?? new JsonArray();
                            foreach (var fielder in fielders)
                                ReplaceValueIfMatch(fielder!.AsObject(), "name", oldName, newName);
                        }
                    }
                }
            }
        }

        private static void ReplaceValueIfMatch(JsonObject node, string propertyName, string oldValue, string newValue)
        {
            if (string.Equals(node[propertyName]?.GetValue<string>(), oldValue, StringComparison.Ordinal))
                node[propertyName] = newValue;
        }
    }
}
