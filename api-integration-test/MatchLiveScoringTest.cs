using System.Text;
using System.Text.Json;
using FluentAssertions;
using WebApi.Models.Analytics;
using WebApi.Models.Matches;

namespace APITest;

[Collection("Sequential")]
public class MatchLiveScoringTest : IDisposable
{
    private sealed record ClubCreateReturn(int ClubId);
    private sealed record TeamCreateReturn(int TeamId);
    private sealed record PlayerCreateReturn(int PlayerId);
    private sealed record SetupPlayerSelectionRequest(int PlayerId, bool IsCaptain, bool IsWicketKeeper, bool IsPlayingXi);
    private sealed record SetupRequest(
        string Name,
        string MatchType,
        int OversPerInnings,
        string Venue,
        DateTime Date,
        DateTime StartTime,
        int HomeTeamId,
        int AwayTeamId,
        int? TossWinnerTeamId,
        string? TossDecision,
        List<SetupPlayerSelectionRequest> HomeTeamSelections,
        List<SetupPlayerSelectionRequest> AwayTeamSelections,
        int BallsPerOver);
    private sealed record SetupSelectionResponse(int PlayerId, string? PlayerName, bool IsPlayingXi, bool IsCaptain, bool IsWicketKeeper);
    private sealed record SetupMatchResponse(
        int MatchId,
        string Name,
        string MatchType,
        int OversPerInnings,
        string Venue,
        DateTime Date,
        DateTime StartTime,
        int HomeTeamId,
        int AwayTeamId,
        int? TossWinnerTeamId,
        string? TossDecision,
        string Status,
        string? Result);
    private sealed record SetupResponse(
        SetupMatchResponse Match,
        List<SetupSelectionResponse> HomeTeamSelections,
        List<SetupSelectionResponse> AwayTeamSelections,
        bool CanStart,
        List<string> ValidationErrors);
    private sealed record LivePlayerOption(int PlayerId, string PlayerName);
    private sealed record LiveBatterState(int PlayerId, string PlayerName, int Runs, int Balls, bool IsOnStrike, bool IsOut);
    private sealed record LiveInningsState(
        int InningsId,
        int InningsNumber,
        string BattingTeamName,
        string BowlingTeamName,
        int Runs,
        int Wickets,
        string Overs,
        int Extras,
        bool IsComplete,
        bool RequiresBowlerSelection,
        LiveBatterState? Striker,
        LiveBatterState? NonStriker,
        LivePlayerOption? CurrentBowler,
        int? PreviousBowlerId,
        List<string> RecentDeliveries);
    private sealed record LiveInningsSummary(int InningsId, int InningsNumber, string BattingTeamName, string BowlingTeamName, int Runs, int Wickets, string Overs, bool IsComplete);
    private sealed record MatchResponse(int MatchId, string Status, string? Result);
    private sealed record SummaryInnings(int InningsId, int InningsNumber, string BattingTeamName, string BowlingTeamName, int Runs, int Wickets, string Overs, int Extras);
    private sealed record SummaryBatter(string PlayerName, int Runs);
    private sealed record SummaryBowler(string PlayerName, int Wickets, int RunsConceded);
    private sealed record MatchKeyPerformersResponse(SummaryBatter? TopScorer, SummaryBowler? BestBowling);
    private sealed record MatchSummaryResponse(
        MatchResponse Match,
        string HomeTeamName,
        string AwayTeamName,
        List<SummaryInnings> Innings,
        MatchKeyPerformersResponse KeyPerformers);
    private sealed record LiveScoreResponse(
        MatchResponse Match,
        bool CanStartInnings,
        bool CanStartNextInnings,
        bool CanUndo,
        int? TargetRuns,
        LiveInningsState? CurrentInnings,
        List<LiveInningsSummary> Innings,
        List<LivePlayerOption> AvailableBatters,
        List<LivePlayerOption> AvailableBowlers);

    private readonly HttpClient _httpClient = new() { BaseAddress = new Uri("http://localhost:4000") };
    private static readonly JsonSerializerOptions _jsonSerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public MatchLiveScoringTest()
    {
        TestHelpers.AuthenticateAsAdminAsync(_httpClient).GetAwaiter().GetResult();
    }

    public void Dispose()
    {
        _httpClient.DeleteAsync("/match").GetAwaiter().GetResult();
        _httpClient.DeleteAsync("/team").GetAwaiter().GetResult();
        _httpClient.DeleteAsync("/player").GetAwaiter().GetResult();
        _httpClient.DeleteAsync("/club").GetAwaiter().GetResult();
    }

    [Fact]
    public async Task GivenLiveInnings_WhenRecordingAndUndoingDeliveries_ThenDashboardStateUpdatesSafely()
    {
        var readyMatch = await CreateReadyMatch("Live Console Fixture", 2);

        var initialState = await GetLive(readyMatch.Match.MatchId);
        initialState.CanStartInnings.Should().BeTrue();

        var liveState = await StartInnings(
            readyMatch.Match.MatchId,
            readyMatch.HomeTeamSelections[0].PlayerId,
            readyMatch.HomeTeamSelections[1].PlayerId);

        liveState.Match.Status.Should().Be("Live");

        liveState = await RecordDelivery(readyMatch.Match.MatchId, "Runs", bowlerId: readyMatch.AwayTeamSelections[0].PlayerId, runs: 1);
        liveState = await RecordDelivery(readyMatch.Match.MatchId, "Runs", bowlerId: readyMatch.AwayTeamSelections[0].PlayerId, runs: 4);
        liveState = await RecordDelivery(readyMatch.Match.MatchId, "Wide", bowlerId: readyMatch.AwayTeamSelections[0].PlayerId, runs: 2);
        liveState = await RecordDelivery(readyMatch.Match.MatchId, "NoBall", bowlerId: readyMatch.AwayTeamSelections[0].PlayerId, runs: 2);
        liveState = await RecordDelivery(
            readyMatch.Match.MatchId,
            "Wicket",
            bowlerId: readyMatch.AwayTeamSelections[0].PlayerId,
            nextBatterId: readyMatch.HomeTeamSelections[2].PlayerId,
            dismissalType: "Bowled");

        liveState.CurrentInnings.Should().NotBeNull();
        liveState.CurrentInnings!.Runs.Should().Be(11);
        liveState.CurrentInnings.Wickets.Should().Be(1);
        liveState.CurrentInnings.Overs.Should().Be("0.3");
        liveState.CurrentInnings.Extras.Should().Be(4);
        liveState.CurrentInnings.RecentDeliveries.Should().BeEquivalentTo(new[] { "1", "4", "WD3", "NB+2", "W" });
        liveState.CurrentInnings.Striker!.PlayerId.Should().Be(readyMatch.HomeTeamSelections[2].PlayerId);
        liveState.CanUndo.Should().BeTrue();

        var afterUndo = await UndoLastDelivery(readyMatch.Match.MatchId);
        afterUndo.CurrentInnings!.Runs.Should().Be(11);
        afterUndo.CurrentInnings.Wickets.Should().Be(0);
        afterUndo.CurrentInnings.Overs.Should().Be("0.2");
        afterUndo.CurrentInnings.Extras.Should().Be(4);
        afterUndo.CurrentInnings.RecentDeliveries.Should().BeEquivalentTo(new[] { "1", "4", "WD3", "NB+2" });
    }

    [Fact]
    public async Task GivenSecondInningsChase_WhenTargetIsPassed_ThenMatchCompletesWithResult()
    {
        var readyMatch = await CreateReadyMatch("Run Chase Fixture", 1);

        await StartInnings(
            readyMatch.Match.MatchId,
            readyMatch.HomeTeamSelections[0].PlayerId,
            readyMatch.HomeTeamSelections[1].PlayerId);

        for (var deliveryIndex = 0; deliveryIndex < 6; deliveryIndex++)
        {
            await RecordDelivery(readyMatch.Match.MatchId, "Runs", bowlerId: readyMatch.AwayTeamSelections[0].PlayerId, runs: 1);
        }

        var inningsBreak = await GetLive(readyMatch.Match.MatchId);
        inningsBreak.Match.Status.Should().Be("InningsBreak");
        inningsBreak.CanStartNextInnings.Should().BeTrue();

        await StartInnings(
            readyMatch.Match.MatchId,
            readyMatch.AwayTeamSelections[0].PlayerId,
            readyMatch.AwayTeamSelections[1].PlayerId);

        var chaseState = await RecordDelivery(readyMatch.Match.MatchId, "Runs", bowlerId: readyMatch.HomeTeamSelections[0].PlayerId, runs: 4);
        chaseState = await RecordDelivery(readyMatch.Match.MatchId, "Runs", bowlerId: readyMatch.HomeTeamSelections[0].PlayerId, runs: 3);

        chaseState.Match.Status.Should().Be("Completed");
        chaseState.Match.Result.Should().Be("Away Team won by 10 wickets");
        chaseState.CurrentInnings!.Runs.Should().Be(7);
        chaseState.TargetRuns.Should().Be(7);
    }

    [Fact]
    public async Task GivenCompletedLiveScoredMatch_WhenReadingSummaryAndCricsheet_ThenDerivedViewsStayAligned()
    {
        var readyMatch = await CreateReadyMatch("Summary Fixture", 1);

        await StartInnings(
            readyMatch.Match.MatchId,
            readyMatch.HomeTeamSelections[0].PlayerId,
            readyMatch.HomeTeamSelections[1].PlayerId);

        for (var deliveryIndex = 0; deliveryIndex < 6; deliveryIndex++)
        {
            await RecordDelivery(readyMatch.Match.MatchId, "Runs", bowlerId: readyMatch.AwayTeamSelections[0].PlayerId, runs: 1);
        }

        await StartInnings(
            readyMatch.Match.MatchId,
            readyMatch.AwayTeamSelections[0].PlayerId,
            readyMatch.AwayTeamSelections[1].PlayerId);

        await RecordDelivery(readyMatch.Match.MatchId, "Runs", bowlerId: readyMatch.HomeTeamSelections[0].PlayerId, runs: 4);
        await RecordDelivery(readyMatch.Match.MatchId, "Runs", bowlerId: readyMatch.HomeTeamSelections[0].PlayerId, runs: 3);

        var summary = await GetSummary(readyMatch.Match.MatchId);
        var cricsheet = await GetCricsheet(readyMatch.Match.MatchId);

        summary.Match.Status.Should().Be("Completed");
        summary.Match.Result.Should().Be("Away Team won by 10 wickets");
        summary.Innings.Should().HaveCount(2);
        summary.Innings[0].Runs.Should().Be(6);
        summary.Innings[1].Runs.Should().Be(7);
        summary.KeyPerformers.TopScorer.Should().NotBeNull();
        summary.KeyPerformers.TopScorer!.Runs.Should().Be(7);

        cricsheet.Innings.Should().HaveCount(2);
        cricsheet.Innings[1].Overs.Should().ContainSingle();
        cricsheet.Info!.Outcome!.Winner.Should().Be("Away Team");
        cricsheet.Info.Outcome.By!.Wickets.Should().Be(10);
    }

    [Fact]
    public async Task GivenEightBallMatchEndedEarly_WhenReadingAnalytics_ThenItCountsWithItsOwnOverLength()
    {
        var readyMatch = await CreateReadyMatch("Eight Ball Fixture", 2, ballsPerOver: 8);
        var matchId = readyMatch.Match.MatchId;

        await StartInnings(matchId, readyMatch.HomeTeamSelections[0].PlayerId, readyMatch.HomeTeamSelections[1].PlayerId);

        for (var deliveryIndex = 0; deliveryIndex < 8; deliveryIndex++)
            await RecordDelivery(matchId, "Runs", bowlerId: readyMatch.AwayTeamSelections[0].PlayerId, runs: 1);

        using var endContent = new StringContent(
            JsonSerializer.Serialize(new { action = "end", reason = "Rain" }), Encoding.UTF8, "application/json");
        var endResponse = await _httpClient.PostAsync($"/match/{matchId}/live/control", endContent);
        endResponse.EnsureSuccessStatusCode();

        var analytics = JsonSerializer.Deserialize<PlayerAnalyticsResponse>(
            await _httpClient.GetStringAsync("/analytics/players"), _jsonSerializerOptions)!;

        analytics.SkippedMatches.Should().BeEmpty();
        var bowler = analytics.Bowling.Single(player => player.PlayerId == readyMatch.AwayTeamSelections[0].PlayerId);
        bowler.Overs.Should().Be("1.0");
        bowler.Economy.Should().Be(8);

        (await GetCricsheet(matchId)).Info!.BallsPerOver.Should().Be(8);
    }

    [Fact]
    public async Task GivenCompletedOver_WhenSameBowlerContinues_ThenDeliveryIsRejected()
    {
        var readyMatch = await CreateReadyMatch("Consecutive Overs Fixture", 3);
        var matchId = readyMatch.Match.MatchId;
        var firstBowler = readyMatch.AwayTeamSelections[0].PlayerId;
        var secondBowler = readyMatch.AwayTeamSelections[1].PlayerId;

        await StartInnings(matchId, readyMatch.HomeTeamSelections[0].PlayerId, readyMatch.HomeTeamSelections[1].PlayerId);

        LiveScoreResponse state = null!;
        for (var ball = 0; ball < 6; ball++)
            state = await RecordDelivery(matchId, "Runs", firstBowler, runs: 1);

        state.CurrentInnings!.RequiresBowlerSelection.Should().BeTrue();
        state.CurrentInnings.PreviousBowlerId.Should().Be(firstBowler);
        await AssertDeliveryRejected(matchId, "Runs", firstBowler, "select a different bowler to start the next over");
        await AssertDeliveryRejected(matchId, "Wide", firstBowler, "select a different bowler to start the next over");

        for (var ball = 0; ball < 6; ball++)
            state = await RecordDelivery(matchId, "Runs", secondBowler, runs: 1);

        // The first bowler can return after someone else's over.
        state = await RecordDelivery(matchId, "Runs", firstBowler, runs: 1);
        state.CurrentInnings!.Overs.Should().Be("2.1");

        // Undoing back to the end of the over brings the restriction back.
        state = await UndoLastDelivery(matchId);
        state.CurrentInnings!.PreviousBowlerId.Should().Be(secondBowler);
        await AssertDeliveryRejected(matchId, "Runs", secondBowler, "select a different bowler to start the next over");
    }

    [Theory]
    [InlineData("Wide")]
    [InlineData("NoBall")]
    public async Task GivenOverStartsWithAnExtra_WhenBowlerIsSwapped_ThenDeliveryIsRejected(string extra)
    {
        var readyMatch = await CreateReadyMatch("Opening Extra Fixture", 3);
        var matchId = readyMatch.Match.MatchId;
        var firstBowler = readyMatch.AwayTeamSelections[0].PlayerId;
        var secondBowler = readyMatch.AwayTeamSelections[1].PlayerId;
        var thirdBowler = readyMatch.AwayTeamSelections[2].PlayerId;
        const string overInProgress = "the current over is already in progress with a different bowler";

        await StartInnings(matchId, readyMatch.HomeTeamSelections[0].PlayerId, readyMatch.HomeTeamSelections[1].PlayerId);

        var state = await RecordDelivery(matchId, extra, firstBowler);
        state.CurrentInnings!.RequiresBowlerSelection.Should().BeFalse();
        state.CurrentInnings.CurrentBowler!.PlayerId.Should().Be(firstBowler);
        await AssertDeliveryRejected(matchId, "Runs", secondBowler, overInProgress);

        for (var ball = 0; ball < 6; ball++)
            await RecordDelivery(matchId, "Runs", firstBowler, runs: 1);

        await RecordDelivery(matchId, extra, secondBowler);
        await AssertDeliveryRejected(matchId, "Runs", thirdBowler, overInProgress);
        await AssertDeliveryRejected(matchId, "Runs", firstBowler, overInProgress);

        state = await RecordDelivery(matchId, "Runs", secondBowler, runs: 1);
        state.CurrentInnings!.Overs.Should().Be("1.1");
    }

    [Fact]
    public async Task GivenBatterRetiresHurt_WhenScoringUndoingAndResuming_ThenEveryViewAgrees()
    {
        var readyMatch = await CreateReadyMatch("Retired Hurt Fixture", 3);
        var matchId = readyMatch.Match.MatchId;
        var bowler = readyMatch.AwayTeamSelections[0].PlayerId;
        var opener = readyMatch.HomeTeamSelections[0].PlayerId;
        var third = readyMatch.HomeTeamSelections[2].PlayerId;

        await StartInnings(matchId, opener, readyMatch.HomeTeamSelections[1].PlayerId);
        await RecordDelivery(matchId, "NoBall", bowler, runs: 4);

        using var withoutNextBatter = new StringContent(
            JsonSerializer.Serialize(new { eventType = "Wicket", bowlerId = bowler, dismissalType = "Retired hurt" }),
            Encoding.UTF8, "application/json");
        var rejected = await _httpClient.PostAsync($"/match/{matchId}/live/delivery", withoutNextBatter);
        rejected.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);

        var state = await RecordDelivery(matchId, "Wicket", bowler, nextBatterId: third, dismissalType: "Retired hurt");
        state.CurrentInnings!.Wickets.Should().Be(0);
        state.CurrentInnings.Overs.Should().Be("0.0");
        state.CurrentInnings.Striker!.PlayerId.Should().Be(third);
        state.AvailableBatters.Last().PlayerId.Should().Be(opener);

        // The ball before the retirement carries it in the Cricsheet document, and undo removes only that.
        var delivery = (await GetCricsheet(matchId)).Innings[0].Overs.Single().Deliveries.Single();
        delivery.Wickets.Single().Kind.Should().Be("Retired hurt");

        state = await UndoLastDelivery(matchId);
        state.CurrentInnings!.Striker!.PlayerId.Should().Be(opener);
        state.CurrentInnings.Striker.Balls.Should().Be(1);
        delivery = (await GetCricsheet(matchId)).Innings[0].Overs.Single().Deliveries.Single();
        delivery.Wickets.Should().BeEmpty();

        await RecordDelivery(matchId, "Wicket", bowler, nextBatterId: third, dismissalType: "Retired hurt");
        state = await RecordDelivery(matchId, "Wicket", bowler, nextBatterId: opener, dismissalType: "Bowled");
        state.CurrentInnings!.Wickets.Should().Be(1);
        state.CurrentInnings.Striker!.PlayerId.Should().Be(opener);
        state.CurrentInnings.Striker.Runs.Should().Be(4);
        state.AvailableBatters.Should().NotContain(player => player.PlayerId == opener);
    }

    private async Task AssertDeliveryRejected(int matchId, string eventType, int bowlerId, string expectedMessage)
    {
        using var jsonContent = new StringContent(
            JsonSerializer.Serialize(new { eventType, runs = 1, bowlerId }), Encoding.UTF8, "application/json");
        var response = await _httpClient.PostAsync($"/match/{matchId}/live/delivery", jsonContent);

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain(expectedMessage);
    }

    private async Task<SetupResponse> CreateReadyMatch(string name, int oversPerInnings, int ballsPerOver = 6)
    {
        var homeClubId = await CreateClub("Home Club");
        var awayClubId = await CreateClub("Away Club");
        var homeTeamId = await CreateTeam("Home Team", homeClubId);
        var awayTeamId = await CreateTeam("Away Team", awayClubId);
        var homePlayers = await CreatePlayers("Home", 11, homeClubId);
        var awayPlayers = await CreatePlayers("Away", 11, awayClubId);

        var setupRequest = new SetupRequest(
            name,
            "T20",
            oversPerInnings,
            "Lords",
            new DateTime(2026, 8, 1),
            new DateTime(2026, 8, 1, 12, 0, 0),
            homeTeamId,
            awayTeamId,
            homeTeamId,
            "Bat",
            BuildSelections(homePlayers, homePlayers[0], homePlayers[1]),
            BuildSelections(awayPlayers, awayPlayers[0], awayPlayers[1]),
            ballsPerOver);

        return await PostSetup(setupRequest);
    }

    private async Task<int> CreateClub(string name)
    {
        using var jsonContent = new StringContent(JsonSerializer.Serialize(new { name }), Encoding.UTF8, "application/json");
        var response = await _httpClient.PostAsync("/club", jsonContent);
        var responseObject = JsonSerializer.Deserialize<ClubCreateReturn?>(await response.Content.ReadAsStreamAsync(), _jsonSerializerOptions);
        return responseObject!.ClubId;
    }

    private async Task<int> CreateTeam(string name, int clubId)
    {
        using var jsonContent = new StringContent(JsonSerializer.Serialize(new { name, clubId }), Encoding.UTF8, "application/json");
        var response = await _httpClient.PostAsync("/team", jsonContent);
        var responseObject = JsonSerializer.Deserialize<TeamCreateReturn?>(await response.Content.ReadAsStreamAsync(), _jsonSerializerOptions);
        return responseObject!.TeamId;
    }

    private async Task<List<int>> CreatePlayers(string prefix, int count, int clubId)
    {
        var playerIds = new List<int>();

        for (var index = 1; index <= count; index++)
        {
            using var jsonContent = new StringContent(
                JsonSerializer.Serialize(new { name = $"{prefix} Player {index}", clubId }),
                Encoding.UTF8,
                "application/json");

            var response = await _httpClient.PostAsync("/player", jsonContent);
            var responseObject = JsonSerializer.Deserialize<PlayerCreateReturn?>(await response.Content.ReadAsStreamAsync(), _jsonSerializerOptions);
            playerIds.Add(responseObject!.PlayerId);
        }

        return playerIds;
    }

    private async Task<SetupResponse> PostSetup(SetupRequest setupRequest)
    {
        using var jsonContent = new StringContent(JsonSerializer.Serialize(setupRequest), Encoding.UTF8, "application/json");
        var response = await _httpClient.PostAsync("/match/setup", jsonContent);
        response.EnsureSuccessStatusCode();

        return (await JsonSerializer.DeserializeAsync<SetupResponse>(await response.Content.ReadAsStreamAsync(), _jsonSerializerOptions))!;
    }

    private async Task<LiveScoreResponse> GetLive(int matchId)
    {
        var response = await _httpClient.GetAsync($"/match/{matchId}/live");
        response.EnsureSuccessStatusCode();
        return (await JsonSerializer.DeserializeAsync<LiveScoreResponse>(await response.Content.ReadAsStreamAsync(), _jsonSerializerOptions))!;
    }

    private async Task<MatchSummaryResponse> GetSummary(int matchId)
    {
        var response = await _httpClient.GetAsync($"/match/{matchId}/summary");
        response.EnsureSuccessStatusCode();
        return (await JsonSerializer.DeserializeAsync<MatchSummaryResponse>(await response.Content.ReadAsStreamAsync(), _jsonSerializerOptions))!;
    }

    private async Task<CricsheetMatchDocument> GetCricsheet(int matchId)
    {
        var response = await _httpClient.GetAsync($"/match/{matchId}/cricsheet");
        response.EnsureSuccessStatusCode();
        return (await JsonSerializer.DeserializeAsync<CricsheetMatchDocument>(await response.Content.ReadAsStreamAsync(), _jsonSerializerOptions))!;
    }

    private async Task<LiveScoreResponse> StartInnings(int matchId, int strikerId, int nonStrikerId)
    {
        using var jsonContent = new StringContent(
            JsonSerializer.Serialize(new { strikerId, nonStrikerId }),
            Encoding.UTF8,
            "application/json");
        var response = await _httpClient.PostAsync($"/match/{matchId}/live/innings", jsonContent);
        response.EnsureSuccessStatusCode();
        return (await JsonSerializer.DeserializeAsync<LiveScoreResponse>(await response.Content.ReadAsStreamAsync(), _jsonSerializerOptions))!;
    }

    private async Task<LiveScoreResponse> RecordDelivery(
        int matchId,
        string eventType,
        int bowlerId,
        int? runs = null,
        int? nextBatterId = null,
        string? dismissalType = null)
    {
        using var jsonContent = new StringContent(
            JsonSerializer.Serialize(new { eventType, runs, bowlerId, nextBatterId, dismissalType }),
            Encoding.UTF8,
            "application/json");
        var response = await _httpClient.PostAsync($"/match/{matchId}/live/delivery", jsonContent);
        response.EnsureSuccessStatusCode();
        return (await JsonSerializer.DeserializeAsync<LiveScoreResponse>(await response.Content.ReadAsStreamAsync(), _jsonSerializerOptions))!;
    }

    private async Task<LiveScoreResponse> UndoLastDelivery(int matchId)
    {
        var response = await _httpClient.PostAsync($"/match/{matchId}/live/undo", content: null);
        response.EnsureSuccessStatusCode();
        return (await JsonSerializer.DeserializeAsync<LiveScoreResponse>(await response.Content.ReadAsStreamAsync(), _jsonSerializerOptions))!;
    }

    private static List<SetupPlayerSelectionRequest> BuildSelections(
        IReadOnlyList<int> playerIds,
        int captainId,
        int wicketKeeperId)
    {
        return playerIds.Select(playerId => new SetupPlayerSelectionRequest(
            playerId,
            playerId == captainId,
            playerId == wicketKeeperId,
            true)).ToList();
    }
}
