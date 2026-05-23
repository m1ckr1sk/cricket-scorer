using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Moq;
using WebApi.Models.Analytics;
using WebApi.Entities;
using WebApi.Models.Matches;
using WebApi.Repositories;
using WebApi.Services;
using Xunit;

namespace WebApi.Tests.Services
{
    public class AnalyticsServiceTests
    {
        [Fact]
        public async Task GetPlayerStats_ReturnsEmpty_WhenNoCompletedMatches()
        {
            var matchRepo = new Mock<IMatchRepository>();
            var liveScoring = new Mock<ILiveScoringService>();
            var playerRepo = new Mock<IPlayerRepository>();
            matchRepo.Setup(r => r.GetAll()).ReturnsAsync(new List<WebApi.Entities.Match>());
            playerRepo.Setup(r => r.GetAll()).ReturnsAsync(new List<WebApi.Entities.Player>());
            var service = new AnalyticsService(matchRepo.Object, liveScoring.Object, playerRepo.Object);
            var result = await service.GetPlayerStats();
            result.Batting.Should().BeEmpty();
            result.Bowling.Should().BeEmpty();
        }

        [Fact]
        public async Task GetPlayerStats_SkipsMatches_IfSummaryThrows()
        {
            var matchRepo = new Mock<IMatchRepository>();
            var liveScoring = new Mock<ILiveScoringService>();
            var playerRepo = new Mock<IPlayerRepository>();
            matchRepo.Setup(r => r.GetAll()).ReturnsAsync(new List<WebApi.Entities.Match> { new WebApi.Entities.Match { MatchId = 1, Status = "Completed" } });
            liveScoring.Setup(s => s.GetSummary(1)).ThrowsAsync(new Exception("fail"));
            playerRepo.Setup(r => r.GetAll()).ReturnsAsync(new List<WebApi.Entities.Player>());
            var service = new AnalyticsService(matchRepo.Object, liveScoring.Object, playerRepo.Object);
            var result = await service.GetPlayerStats();
            result.Batting.Should().BeEmpty();
            result.Bowling.Should().BeEmpty();
        }

        [Fact]
        public async Task GetPlayerStats_AggregatesBattingStatsCorrectly()
        {
            var matchRepo = new Mock<IMatchRepository>();
            var liveScoring = new Mock<ILiveScoringService>();
            var playerRepo = new Mock<IPlayerRepository>();
            var player = new WebApi.Entities.Player { PlayerId = 1, Name = "Alice", ClubId = 1, ClubName = "A Club" };
            matchRepo.Setup(r => r.GetAll()).ReturnsAsync(new List<WebApi.Entities.Match> {
                new WebApi.Entities.Match { MatchId = 1, Status = "Completed" }
            });
            playerRepo.Setup(r => r.GetAll()).ReturnsAsync(new List<WebApi.Entities.Player> { player });
            liveScoring.Setup(s => s.GetSummary(1)).ReturnsAsync(new MatchSummaryResponse
            {
                Innings = new List<InningsScorecardSummary> {
                    new InningsScorecardSummary {
                        BattingScorecard = new List<LiveBatterState> {
                            new LiveBatterState {
                                PlayerId = 1,
                                PlayerName = "Alice",
                                Runs = 55,
                                Balls = 30,
                                Fours = 6,
                                Sixes = 2,
                                IsOut = false
                            }
                        },
                        BowlingScorecard = new List<LiveBowlerState>()
                    }
                }
            });
            var service = new AnalyticsService(matchRepo.Object, liveScoring.Object, playerRepo.Object);
            var result = await service.GetPlayerStats();
            result.Batting.Should().HaveCount(1);
            var stats = result.Batting[0];
            stats.PlayerId.Should().Be(1);
            stats.PlayerName.Should().Be("Alice");
            stats.ClubName.Should().Be("A Club");
            stats.Matches.Should().Be(1);
            stats.Innings.Should().Be(1);
            stats.NotOuts.Should().Be(1);
            stats.TotalRuns.Should().Be(55);
            stats.HighScore.Should().Be(55);
            stats.BallsFaced.Should().Be(30);
            stats.Fours.Should().Be(6);
            stats.Sixes.Should().Be(2);
            stats.Fifties.Should().Be(1);
            stats.Hundreds.Should().Be(0);
            stats.Average.Should().Be(55);
            stats.StrikeRate.Should().BeApproximately(183.33, 0.1);
        }

        [Fact]
        public async Task AnalyticsEndpoint_ReturnsCorrectPlayerTeamMappingAndStats_AfterCricsheetIngestion()
        {
            // Arrange: Import Cricsheet match
            var httpClient = new System.Net.Http.HttpClient { BaseAddress = new Uri("http://localhost:4000") };
            await APITest.TestHelpers.AuthenticateAsAdminAsync(httpClient);
            var cricsheetJson = await System.IO.File.ReadAllTextAsync("database/test-cricsheet.json");
            var createResponse = await httpClient.PostAsync(
                "/match/cricsheet",
                new System.Net.Http.StringContent(cricsheetJson, System.Text.Encoding.UTF8, "application/json"));
            createResponse.EnsureSuccessStatusCode();
            var matchResult = await System.Text.Json.JsonSerializer.DeserializeAsync<APITest.CricsheetSchemaTest.MatchCreateReturn>(
                await createResponse.Content.ReadAsStreamAsync(),
                new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            matchResult.Should().NotBeNull();

            // Act: Call analytics endpoint
            var analyticsResponse = await httpClient.GetAsync("/analytics/players");
            analyticsResponse.EnsureSuccessStatusCode();
            var analyticsJson = await analyticsResponse.Content.ReadAsStringAsync();
            var analytics = System.Text.Json.JsonSerializer.Deserialize<WebApi.Models.Analytics.PlayerAnalyticsResponse>(analyticsJson, new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            analytics.Should().NotBeNull();

            // Assert: Check player-team mapping and stats for a few key players from the Cricsheet
            var usaPlayer = analytics.Batting.FirstOrDefault(p => p.PlayerName == "A Thyagarajan");
            usaPlayer.Should().NotBeNull();
            usaPlayer.ClubName.Should().Be("United States of America");
            // Add more detailed assertions as needed, e.g. runs, wickets, etc., based on test-cricsheet.json
            // Example:
            // usaPlayer.TotalRuns.Should().Be( /* expected runs from cricsheet */ );
            // ...
            // Repeat for Argentina player
            var argPlayer = analytics.Batting.FirstOrDefault(p => p.PlayerName == "MJ Paterlini");
            argPlayer.Should().NotBeNull();
            argPlayer.ClubName.Should().Be("Argentina");
            // ...
        }
        // Add more tests for bowling aggregation as needed
    }
}
