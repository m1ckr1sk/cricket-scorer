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
        int BallsPerOver,
        string Gender,
        bool LastManStanding,
        int WideRunsValue = 1,
        bool RebowlWides = true,
        int? BowlerOverLimit = null,
        int? MaxBallsPerBatter = null,
        int PlayersPerSide = 11);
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
    private sealed record LiveBatterState(int PlayerId, string PlayerName, int Runs, int Balls, bool IsOnStrike, bool IsOut, bool HasBatted);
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
        List<LiveBatterState> BattingScorecard,
        List<string> RecentDeliveries);
    private sealed record LiveInningsSummary(int InningsId, int InningsNumber, string BattingTeamName, string BowlingTeamName, int Runs, int Wickets, string Overs, bool IsComplete);
    private sealed record MatchResponse(int MatchId, string Name, string Status, string? Result, string? PauseReason);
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
        bool EndedEarly,
        int? LastDeliveryId,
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
        delivery.Wickets.Single().Kind.Should().Be("retired hurt");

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

    [Fact]
    public async Task GivenFinishedMatch_WhenExportedAndImported_ThenTheScorecardsMatch()
    {
        // Both sides are called "1st XI" and use the same eleven names.
        var readyMatch = await CreateReadyMatch("Round Trip Fixture", 1, homeTeam: "1st XI", awayTeam: "1st XI", sharedPlayerName: true);
        var matchId = readyMatch.Match.MatchId;
        var home = readyMatch.HomeTeamSelections.Select(player => player.PlayerId).ToList();
        var away = readyMatch.AwayTeamSelections.Select(player => player.PlayerId).ToList();

        await StartInnings(matchId, home[0], home[1]);
        await RecordDelivery(matchId, "NoBall", away[0], runs: 2, noBallAdditionalType: "Byes");
        await RecordDelivery(matchId, "Wicket", away[0], nextBatterId: home[2], dismissalType: "Run out", fielderId: away[3], secondFielderId: away[4]);
        await RecordDelivery(matchId, "Wicket", away[0], nextBatterId: home[3], dismissalType: "Retired hurt");
        await RecordDelivery(matchId, "Wide", away[0], runs: 1);
        await RecordDelivery(matchId, "LegBye", away[0], runs: 1);
        for (var ball = 0; ball < 4; ball++)
            await RecordDelivery(matchId, "Runs", away[0], runs: 1);

        await StartInnings(matchId, away[0], away[1]);
        await RecordDelivery(matchId, "Runs", home[0], runs: 6);
        await RecordDelivery(matchId, "Runs", home[0], runs: 6);

        var exportedJson = await _httpClient.GetStringAsync($"/match/{matchId}/cricsheet");
        var exported = JsonSerializer.Deserialize<CricsheetMatchDocument>(exportedJson)!;
        exported.Info!.Teams.Should().Equal("Home Club 1st XI", "Away Club 1st XI");
        exported.Info.Registry!.People.Should().HaveCount(22).And.ContainKey("Home Player 1 (2)");
        (exported.Info.Gender, exported.Info.TeamType, exported.Info.Season).Should().Be(("female", "club", "2026"));
        exported.Info.Toss!.Decision.Should().Be("bat");
        exported.Info.Outcome!.Winner.Should().Be("Away Club 1st XI");

        var balls = exported.Innings[0].Overs.Single().Deliveries;
        (balls[0].Extras!.NoBalls, balls[0].Extras!.Byes).Should().Be((1, 2));
        balls[1].Wickets[0].Fielders.Select(fielder => fielder.Name).Should().Equal("Home Player 4 (2)", "Home Player 5 (2)");

        using var importContent = new StringContent(exportedJson, Encoding.UTF8, "application/json");
        var response = await _httpClient.PostAsync("/match/cricsheet", importContent);
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var importedId = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("matchId").GetInt32();

        (await ReadScorecards(importedId)).Should().BeEquivalentTo(await ReadScorecards(matchId));
    }

    [Fact]
    public async Task GivenWinningRun_WhenUndone_ThenTheExportHasNoResultUntilTheMatchEnds()
    {
        var readyMatch = await CreateReadyMatch("Undo Result Fixture", 1);
        var matchId = readyMatch.Match.MatchId;
        var home = readyMatch.HomeTeamSelections[0].PlayerId;

        await StartInnings(matchId, home, readyMatch.HomeTeamSelections[1].PlayerId);
        for (var ball = 0; ball < 6; ball++)
            await RecordDelivery(matchId, "Runs", readyMatch.AwayTeamSelections[0].PlayerId, runs: 0);

        await StartInnings(matchId, readyMatch.AwayTeamSelections[0].PlayerId, readyMatch.AwayTeamSelections[1].PlayerId);
        await RecordDelivery(matchId, "Runs", home, runs: 1);
        (await GetCricsheet(matchId)).Info!.Outcome!.Winner.Should().Be("Away Team");

        await UndoLastDelivery(matchId);
        var undone = await GetCricsheet(matchId);
        undone.Info!.Outcome.Should().BeNull();
        undone.Innings.Should().ContainSingle();

        using var endContent = new StringContent(
            JsonSerializer.Serialize(new { action = "end", reason = "Rain" }), Encoding.UTF8, "application/json");
        (await _httpClient.PostAsync($"/match/{matchId}/live/control", endContent)).EnsureSuccessStatusCode();

        var ended = await _httpClient.GetStringAsync($"/match/{matchId}/cricsheet");
        JsonSerializer.Deserialize<CricsheetMatchDocument>(ended)!.Info!.Outcome!.Result.Should().Be("no result");
        using var importContent = new StringContent(ended, Encoding.UTF8, "application/json");
        var response = await _httpClient.PostAsync("/match/cricsheet", importContent);
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task GivenAMatchScoredHere_WhenAPlayerIsRenamed_ThenTheExportStillAgreesWithTheScorecard()
    {
        var (matchId, home, away) = await StartMatch("Renamed Player Fixture");
        await RecordDelivery(matchId, "Runs", away[0], runs: 1);

        using var rename = TestHelpers.GetJsonStringContent(new { name = "New Name" });
        (await _httpClient.PutAsync($"/player/{home[0]}", rename)).EnsureSuccessStatusCode();
        await RecordDelivery(matchId, "Runs", away[0], runs: 0);

        (await GetLive(matchId)).CurrentInnings!.NonStriker!.PlayerName.Should().Be("New Name");
        var export = await GetCricsheet(matchId);
        export.Info!.Players["Home Team"].Should().Contain("New Name");
        export.Innings.Single().Overs.Single().Deliveries.Select(delivery => (delivery.Batter, delivery.NonStriker))
            .Should().Equal(("New Name", "Home Player 2"), ("Home Player 2", "New Name"));
    }

    [Fact]
    public async Task GivenLastManStanding_WhenExported_ThenItCanBeImported()
    {
        var readyMatch = await CreateReadyMatch("Last Man Fixture", 2, lastManStanding: true);
        var matchId = readyMatch.Match.MatchId;
        var home = readyMatch.HomeTeamSelections.Select(player => player.PlayerId).ToList();
        var bowlers = readyMatch.AwayTeamSelections.Select(player => player.PlayerId).ToList();

        await StartInnings(matchId, home[0], home[1]);
        for (var wicket = 0; wicket < 10; wicket++)
        {
            int? next = wicket < 9 ? home[wicket + 2] : null;
            await RecordDelivery(matchId, "Wicket", bowlers[wicket / 6], nextBatterId: next, dismissalType: "Bowled");
        }

        await RecordDelivery(matchId, "Runs", bowlers[1], runs: 4);
        using var endContent = new StringContent(
            JsonSerializer.Serialize(new { action = "end", reason = "Rain" }), Encoding.UTF8, "application/json");
        (await _httpClient.PostAsync($"/match/{matchId}/live/control", endContent)).EnsureSuccessStatusCode();

        var exported = await _httpClient.GetStringAsync($"/match/{matchId}/cricsheet");
        JsonSerializer.Deserialize<CricsheetMatchDocument>(exported)!
            .Innings[0].Overs[^1].Deliveries[^1].NonStriker.Should().BeNull();
        using var importContent = new StringContent(exported, Encoding.UTF8, "application/json");
        var response = await _httpClient.PostAsync("/match/cricsheet", importContent);
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task GivenNoBallByes_WhenRecorded_ThenTheyAreExtrasAndRotateTheStrike()
    {
        var (matchId, home, away) = await StartMatch("No-ball Byes Fixture");

        var state = await RecordDelivery(matchId, "NoBall", away[0], runs: 3, noBallAdditionalType: "Byes");

        (state.CurrentInnings!.Runs, state.CurrentInnings.Extras, state.CurrentInnings.Overs).Should().Be((4, 4, "0.0"));
        state.CurrentInnings.RecentDeliveries.Should().Equal("NB+B3");
        state.CurrentInnings.Striker!.PlayerId.Should().Be(home[1]);
        (state.CurrentInnings.NonStriker!.Runs, state.CurrentInnings.NonStriker.Balls).Should().Be((0, 1));

        await AssertRejected(matchId, "delivery", new { eventType = "NoBall", runs = 1, bowlerId = away[0], noBallAdditionalType = "LegByes" },
            "no-ball additional runs type must be Runs or Byes");
        (await GetLive(matchId)).CurrentInnings!.Runs.Should().Be(4);
    }

    [Fact]
    public async Task GivenLiveInnings_WhenAnInvalidStrikerIsChosen_ThenItIsRejected()
    {
        var (matchId, home, away) = await StartMatch("Invalid Strike Fixture");

        await AssertRejected(matchId, "strike", new { strikerId = home[2] }, "selected striker must be one of the current batters");
        await AssertRejected(matchId, "strike", new { strikerId = away[0] }, "selected striker must be one of the current batters");
        await AssertRejected(matchId, "strike", new { strikerId = (int?)null }, "StrikerId");

        (await GetLive(matchId)).CurrentInnings!.Striker!.PlayerId.Should().Be(home[0]);
    }

    [Fact]
    public async Task GivenLiveInnings_WhenTheStrikerIsChanged_ThenItLastsThroughRefreshDeliveriesAndUndo()
    {
        var (matchId, home, away) = await StartMatch("Strike Fixture");

        (await PostLive(matchId, "strike", new { strikerId = home[1] })).CurrentInnings!.Striker!.PlayerId.Should().Be(home[1]);
        (await GetLive(matchId)).CurrentInnings!.Striker!.PlayerId.Should().Be(home[1]);

        var state = await RecordDelivery(matchId, "Runs", away[0], runs: 2);
        (state.CurrentInnings!.Striker!.PlayerId, state.CurrentInnings.Striker.Runs).Should().Be((home[1], 2));

        state = await UndoLastDelivery(matchId);
        (state.CurrentInnings!.Striker!.PlayerId, state.CurrentInnings.Striker.Runs).Should().Be((home[1], 0));

        // Strike rotates as usual from there, and the match file agrees.
        state = await RecordDelivery(matchId, "Runs", away[0], runs: 1);
        state.CurrentInnings!.Striker!.PlayerId.Should().Be(home[0]);
        state = await PostLive(matchId, "strike", new { strikerId = home[1] });
        state = await RecordDelivery(matchId, "Runs", away[0], runs: 4);
        (state.CurrentInnings!.Striker!.PlayerId, state.CurrentInnings.Striker.Runs).Should().Be((home[1], 5));
        state.CurrentInnings.NonStriker!.Runs.Should().Be(0);

        var balls = (await GetCricsheet(matchId)).Innings.Single().Overs.Single().Deliveries;
        balls.Select(ball => ball.Batter).Distinct().Should().ContainSingle();
        balls.Select(ball => ball.NonStriker).Distinct().Should().ContainSingle().Which.Should().NotBe(balls[0].Batter);
    }

    [Fact]
    public async Task GivenPausedMatch_WhenResumed_ThenScoringCarriesOnFromTheSamePlace()
    {
        var (matchId, home, away) = await StartMatch("Pause Fixture");
        await RecordDelivery(matchId, "Runs", away[0], runs: 1);

        await AssertRejected(matchId, "control", new { action = "Pause", reason = " " }, "eason");
        await AssertRejected(matchId, "control", new { action = "Resume", reason = "Dry" }, "only paused matches can be resumed");

        var state = await PostLive(matchId, "control", new { action = "Pause", reason = "Rain" });
        (state.Match.Status, state.Match.PauseReason, state.Match.Result, state.CanUndo).Should().Be(("Paused", "Rain", null, false));
        state.CurrentInnings!.Runs.Should().Be(1);

        await AssertRejected(matchId, "control", new { action = "Pause", reason = "Rain" }, "the match is already paused");
        await AssertRejected(matchId, "delivery", new { eventType = "Runs", runs = 1, bowlerId = away[0] }, "the match is paused");
        await AssertRejected(matchId, "strike", new { strikerId = home[0] }, "the match is paused");
        await AssertRejected(matchId, "undo", new { }, "the match is paused");
        (await GetLive(matchId)).CurrentInnings!.Runs.Should().Be(1);

        state = await PostLive(matchId, "control", new { action = "Resume", reason = "Dry" });
        (state.Match.Status, state.Match.PauseReason, state.Match.Result).Should().Be(("Live", null, null));
        state = await RecordDelivery(matchId, "Runs", away[0], runs: 2);
        (state.CurrentInnings!.Runs, state.CurrentInnings.Overs).Should().Be((3, "0.2"));
    }

    [Fact]
    public async Task GivenMatchPausedAtTheInningsBreak_WhenResumed_ThenItIsStillTheInningsBreak()
    {
        var (matchId, _, away) = await StartMatch("Innings Break Pause Fixture", oversPerInnings: 1);
        for (var ball = 0; ball < 6; ball++)
            await RecordDelivery(matchId, "Runs", away[0], runs: 1);

        var state = await PostLive(matchId, "control", new { action = "Pause", reason = "Rain" });
        (state.Match.Status, state.Match.PauseReason, state.CanStartNextInnings).Should().Be(("Paused", "Rain", false));
        await AssertRejected(matchId, "innings", new { strikerId = away[0], nonStrikerId = away[1] }, "the match is paused");

        state = await PostLive(matchId, "control", new { action = "Resume" });

        (state.Match.Status, state.Match.Result, state.Match.PauseReason).Should().Be(("InningsBreak", null, null));
        state.CanStartNextInnings.Should().BeTrue();
    }

    [Fact]
    public async Task GivenLiveMatch_WhenEndedEarly_ThenItIsCompletedWithTheReason()
    {
        var (matchId, _, away) = await StartMatch("Ended Early Fixture");
        await RecordDelivery(matchId, "Runs", away[0], runs: 4);

        await AssertRejected(matchId, "control", new { action = "Abandon", reason = "Rain" }, "unsupported match control action");

        var state = await PostLive(matchId, "control", new { action = "End", reason = "Rain" });
        (state.Match.Status, state.Match.Result).Should().Be(("Completed", "Ended early: Rain"));
        state.CurrentInnings!.Runs.Should().Be(4);

        await AssertRejected(matchId, "control", new { action = "Pause", reason = "Rain" }, "completed matches cannot be paused");
        await AssertRejected(matchId, "control", new { action = "End", reason = "Dark" }, "the match has already finished");
        (await GetSummary(matchId)).Match.Result.Should().Be("Ended early: Rain");
    }

    [Fact]
    public async Task GivenMatchEndedEarly_WhenScoringContinues_ThenItIsRejected()
    {
        var (matchId, home, away) = await StartMatch("Closed Match Fixture");
        await RecordDelivery(matchId, "Runs", away[0], runs: 4);
        await PostLive(matchId, "control", new { action = "End", reason = "Rain" });

        await AssertRejected(matchId, "delivery", new { eventType = "Runs", runs = 1, bowlerId = away[0] }, "the match has finished");
        await AssertRejected(matchId, "strike", new { strikerId = home[1] }, "the match has finished");

        var state = await GetLive(matchId);
        (state.Match.Status, state.Match.Result, state.CurrentInnings!.Runs).Should().Be(("Completed", "Ended early: Rain", 4));
    }

    [Fact]
    public async Task GivenMatchEndedEarly_WhenUndone_ThenItReopensWithEveryDelivery()
    {
        var (matchId, _, away) = await StartMatch("Reopened Fixture", oversPerInnings: 1);
        await RecordDelivery(matchId, "Runs", away[0], runs: 4);
        await PostLive(matchId, "control", new { action = "Pause", reason = "Rain" });
        var state = await PostLive(matchId, "control", new { action = "End", reason = "Rain" });
        (state.EndedEarly, state.CanUndo, state.Match.PauseReason).Should().Be((true, true, null));
        (await GetCricsheet(matchId)).Info!.Outcome.Should().NotBeNull();

        state = await UndoLastDelivery(matchId);
        (state.Match.Status, state.Match.Result, state.EndedEarly, state.CurrentInnings!.Runs).Should().Be(("Live", null, false, 4));
        (await GetCricsheet(matchId)).Info!.Outcome.Should().BeNull();

        // Ended at the break, it reopens at the break, and only the next undo removes a ball.
        for (var ball = 0; ball < 5; ball++)
            await RecordDelivery(matchId, "Runs", away[0], runs: 0);
        state = await PostLive(matchId, "control", new { action = "End", reason = "Rain" });
        (state.EndedEarly, state.CanStartNextInnings).Should().Be((true, false));
        await AssertRejected(matchId, "innings", new { strikerId = away[0], nonStrikerId = away[1] }, "the match has finished");

        state = await UndoLastDelivery(matchId);
        (state.Match.Status, state.CanStartNextInnings, state.CurrentInnings!.Overs).Should().Be(("InningsBreak", true, "1.0"));
        state = await UndoLastDelivery(matchId);
        (state.Match.Status, state.CurrentInnings!.Overs).Should().Be(("Live", "0.5"));
    }

    [Fact]
    public async Task GivenMatchPlayedToAResult_WhenUndone_ThenTheLastBallIsRemoved()
    {
        var (matchId, home, away) = await StartMatch("Finished Fixture", oversPerInnings: 1);
        for (var ball = 0; ball < 6; ball++)
            await RecordDelivery(matchId, "Runs", away[0], runs: 0);
        await StartInnings(matchId, away[0], away[1]);
        var state = await RecordDelivery(matchId, "Runs", home[0], runs: 1);
        (state.Match.Status, state.EndedEarly, state.CanUndo).Should().Be(("Completed", false, true));

        await AssertRejected(matchId, "delivery", new { eventType = "Runs", runs = 1, bowlerId = home[0] }, "the match has finished");
        await AssertRejected(matchId, "control", new { action = "End", reason = "Rain" }, "the match has already finished");

        state = await UndoLastDelivery(matchId);
        (state.Match.Status, state.Match.Result, state.CurrentInnings!.Runs).Should().Be(("Live", null, 0));
    }

    [Fact]
    public async Task GivenMatchNotStarted_WhenPaused_ThenItIsRejectedAndStaysReady()
    {
        var matchId = (await CreateReadyMatch("Not Started Fixture", 1)).Match.MatchId;

        await AssertRejected(matchId, "control", new { action = "Pause", reason = "Rain" }, "only matches in progress can be paused");
        await AssertRejected(matchId, "undo", new { }, "there is no live scoring data to undo");
        (await GetLive(matchId)).Match.Status.Should().Be("ReadyToStart");

        // It can still be rained off without a ball bowled.
        var state = await PostLive(matchId, "control", new { action = "End", reason = "Rain" });
        (state.Match.Status, state.CanStartInnings, state.CanUndo).Should().Be(("Completed", false, false));
    }

    [Fact]
    public async Task GivenScoringHasStarted_WhenTheSetupIsSaved_ThenOnlyTheDetailsCanChange()
    {
        SetupRequest original = null!;
        var (matchId, home, away) = await StartMatch("Locked Fixture", withRules: rules => original = rules);
        await RecordDelivery(matchId, "Runs", away[0], runs: 4);
        await PostLive(matchId, "control", new { action = "Pause", reason = "Rain" });

        var withoutPlayers = original with { HomeTeamSelections = [] };
        var otherCaptain = original with { HomeTeamSelections = BuildSelections(home, home[2], home[1]) };
        foreach (var change in new[]
        {
            withoutPlayers, otherCaptain,
            original with { HomeTeamId = original.AwayTeamId, AwayTeamId = original.HomeTeamId },
            original with { TossDecision = "Bowl" },
            original with { TossWinnerTeamId = null },
            original with { OversPerInnings = 2 },
            original with { MatchType = "ODI" },
            original with { BallsPerOver = 5 },
            original with { WideRunsValue = 2 },
            original with { MaxBallsPerBatter = 5 }
        })
        {
            var refused = await PutSetup(matchId, change);
            refused.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest, change.ToString());
            (await refused.Content.ReadAsStringAsync()).Should().Contain("scoring has started");
        }

        var saved = await PutSetup(matchId, original with { Name = "Moved Fixture", Venue = "Oval", Date = new DateTime(2027, 5, 1) });
        saved.StatusCode.Should().Be(System.Net.HttpStatusCode.OK, await saved.Content.ReadAsStringAsync());
        using var setup = JsonDocument.Parse(await saved.Content.ReadAsStringAsync());
        setup.RootElement.GetProperty("isLocked").GetBoolean().Should().BeTrue();

        var state = await GetLive(matchId);
        (state.Match.Name, state.Match.Status, state.Match.PauseReason, state.CurrentInnings!.Runs).Should().Be(("Moved Fixture", "Paused", "Rain", 4));
        var info = (await GetCricsheet(matchId)).Info!;
        (info.Venue, info.Dates.Single()).Should().Be(("Oval", "2027-05-01"));
    }

    [Fact]
    public async Task GivenScoringHasStarted_WhenTheMatchIsUpdated_ThenTheStatusTeamsAndDocumentAreProtected()
    {
        var (matchId, _, away) = await StartMatch("Protected Fixture");
        await RecordDelivery(matchId, "Runs", away[0], runs: 4);
        var match = (await GetLive(matchId)).Match;

        async Task<System.Net.HttpStatusCode> Put(string path, object body)
        {
            using var content = TestHelpers.GetJsonStringContent(body);
            return (await _httpClient.PutAsync($"/match/{matchId}{path}", content)).StatusCode;
        }

        var date = new DateTime(2026, 8, 2);
        (await Put("", new { venue = "Oval", date, status = "Completed" })).Should().Be(System.Net.HttpStatusCode.BadRequest);
        (await Put("", new { venue = "Oval", date, oversPerInnings = 1 })).Should().Be(System.Net.HttpStatusCode.BadRequest);
        (await Put("", new { venue = "Oval", date, tossDecision = "Bowl" })).Should().Be(System.Net.HttpStatusCode.BadRequest);
        (await Put("/cricsheet", await GetCricsheet(matchId))).Should().Be(System.Net.HttpStatusCode.BadRequest);

        (await Put("", new { venue = "Oval", date, status = "Live", oversPerInnings = 3 })).Should().Be(System.Net.HttpStatusCode.OK);
        var state = await GetLive(matchId);
        (state.Match.Status, state.CurrentInnings!.Runs).Should().Be((match.Status, 4));
        (await GetCricsheet(matchId)).Info!.Venue.Should().Be("Oval");
    }

    [Fact]
    public async Task GivenImportedMatch_WhenTheSetupIsSaved_ThenItStaysCompletedAndLocked()
    {
        var (matchId, _, away) = await StartMatch("Imported Fixture");
        await RecordDelivery(matchId, "Runs", away[0], runs: 4);
        await PostLive(matchId, "control", new { action = "End", reason = "Rain" });

        // Test matches have no overs limit, but the setup form always sends one.
        var document = System.Text.Json.Nodes.JsonNode.Parse(await _httpClient.GetStringAsync($"/match/{matchId}/cricsheet"))!;
        document["info"]!.AsObject().Remove("overs");
        using var import = new StringContent(document.ToJsonString(), Encoding.UTF8, "application/json");
        var created = await _httpClient.PostAsync("/match/cricsheet", import);
        created.EnsureSuccessStatusCode();
        using var createdBody = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var importedId = createdBody.RootElement.GetProperty("matchId").GetInt32();

        using var setup = JsonDocument.Parse(await _httpClient.GetStringAsync($"/match/{importedId}/setup"));
        setup.RootElement.GetProperty("isLocked").GetBoolean().Should().BeTrue();
        var match = setup.RootElement.GetProperty("match");
        List<SetupPlayerSelectionRequest> Players(string side) => setup.RootElement.GetProperty(side)
            .Deserialize<List<SetupPlayerSelectionRequest>>(_jsonSerializerOptions)!;
        var request = new SetupRequest(
            "Renamed Fixture", match.GetProperty("matchType").GetString()!, 20, "Oval",
            match.GetProperty("date").GetDateTime(), match.GetProperty("startTime").GetDateTime(),
            match.GetProperty("homeTeamId").GetInt32(), match.GetProperty("awayTeamId").GetInt32(),
            match.GetProperty("tossWinnerTeamId").GetInt32(), match.GetProperty("tossDecision").GetString(),
            Players("homeTeamSelections"), Players("awayTeamSelections"), 6, "male", false);

        var saved = await PutSetup(importedId, request);
        saved.StatusCode.Should().Be(System.Net.HttpStatusCode.OK, await saved.Content.ReadAsStringAsync());
        (await PutSetup(importedId, request with { HomeTeamSelections = [] })).StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);

        using var after = JsonDocument.Parse(await _httpClient.GetStringAsync($"/match/{importedId}"));
        after.RootElement.GetProperty("name").GetString().Should().Be("Renamed Fixture");
        after.RootElement.GetProperty("status").GetString().Should().Be("Completed");
        after.RootElement.TryGetProperty("oversPerInnings", out _).Should().BeFalse("empty values are left out");
        (await GetSummary(importedId)).Innings.Single().Runs.Should().Be(4);
    }

    [Fact]
    public async Task GivenBattersChosenOutOfOrder_WhenScoring_ThenEveryCardIsInBattingOrder()
    {
        var ready = await CreateReadyMatch("Batting Order Fixture", 3);
        var matchId = ready.Match.MatchId;
        var home = ready.HomeTeamSelections.Select(player => player.PlayerId).ToList();
        var bowler = ready.AwayTeamSelections[0].PlayerId;

        async Task<List<string>> ReadCard(string path, int id)
        {
            using var body = JsonDocument.Parse(await _httpClient.GetStringAsync($"/match/{id}/{path}"));
            var innings = path == "live" ? body.RootElement.GetProperty("currentInnings") : body.RootElement.GetProperty("innings")[0];
            return innings.GetProperty("battingScorecard").EnumerateArray()
                .Where(batter => batter.GetProperty("hasBatted").GetBoolean())
                .Select(batter => batter.GetProperty("playerName").GetString()!).ToList();
        }

        await StartInnings(matchId, home[6], home[3]);
        (await ReadCard("live", matchId)).Should().Equal("Home Player 7", "Home Player 4");
        await RecordDelivery(matchId, "Wicket", bowler, nextBatterId: home[9], dismissalType: "Bowled");
        (await ReadCard("live", matchId)).Should().Equal("Home Player 7", "Home Player 4", "Home Player 10");
        await UndoLastDelivery(matchId);
        (await ReadCard("live", matchId)).Should().Equal("Home Player 7", "Home Player 4");
        await RecordDelivery(matchId, "Wicket", bowler, nextBatterId: home[0], dismissalType: "Bowled");
        await RecordDelivery(matchId, "Runs", bowler, runs: 1);

        var expected = new[] { "Home Player 7", "Home Player 4", "Home Player 1" };
        (await ReadCard("live", matchId)).Should().Equal(expected);
        (await ReadCard("summary", matchId)).Should().Equal(expected);

        // The same match gives the same card when it is imported.
        await PostLive(matchId, "control", new { action = "End", reason = "Rain" });
        using var import = new StringContent(await _httpClient.GetStringAsync($"/match/{matchId}/cricsheet"), Encoding.UTF8, "application/json");
        var created = await _httpClient.PostAsync("/match/cricsheet", import);
        created.EnsureSuccessStatusCode();
        using var createdBody = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        (await ReadCard("summary", createdBody.RootElement.GetProperty("matchId").GetInt32())).Should().Equal(expected);
    }

    [Theory]
    [InlineData(11, false, 0, 10)]
    [InlineData(11, false, 1, 9)]
    [InlineData(11, true, 1, 10)]
    [InlineData(6, false, 0, 5)]
    [InlineData(6, false, 2, 3)]
    [InlineData(6, true, 2, 4)]
    public async Task GivenASuccessfulChase_WhenTheMatchEnds_ThenTheMarginIsTheWicketsInHand(
        int playersPerSide, bool lastManStanding, int wicketsLost, int margin)
    {
        var ready = await CreateReadyMatch("Margin Fixture", 1, lastManStanding: lastManStanding, playersPerSide: playersPerSide);
        var matchId = ready.Match.MatchId;
        var home = ready.HomeTeamSelections.Select(player => player.PlayerId).ToList();
        var away = ready.AwayTeamSelections.Select(player => player.PlayerId).ToList();

        await StartInnings(matchId, home[0], home[1]);
        for (var ball = 0; ball < 6; ball++)
            await RecordDelivery(matchId, "Runs", away[0], runs: 0);

        await StartInnings(matchId, away[0], away[1]);
        for (var wicket = 0; wicket < wicketsLost; wicket++)
            await RecordDelivery(matchId, "Wicket", home[0], nextBatterId: away[wicket + 2], dismissalType: "Bowled");
        var state = await RecordDelivery(matchId, "Runs", home[0], runs: 1);

        state.Match.Result.Should().Be($"Away Team won by {margin} wickets");
        (await GetCricsheet(matchId)).Info!.Outcome!.By!.Wickets.Should().Be(margin);
    }

    [Theory]
    [InlineData(11, false)]
    [InlineData(6, false)]
    [InlineData(6, true)]
    [InlineData(13, false)]
    public async Task GivenBattersYetToBat_WhenAWicketFalls_ThenTheNextBatterIsRequired(int playersPerSide, bool lastManStanding)
    {
        var ready = await CreateReadyMatch("Next Batter Fixture", 5, lastManStanding: lastManStanding, playersPerSide: playersPerSide);
        var matchId = ready.Match.MatchId;
        var home = ready.HomeTeamSelections.Select(player => player.PlayerId).ToList();
        var away = ready.AwayTeamSelections.Select(player => player.PlayerId).ToList();
        var lastWicket = lastManStanding ? playersPerSide : playersPerSide - 1;

        await StartInnings(matchId, home[0], home[1]);
        for (var wicket = 1; wicket <= lastWicket; wicket++)
        {
            var bowler = away[(wicket - 1) / 6];
            int? next = wicket + 1 < playersPerSide ? home[wicket + 1] : null;
            if (next.HasValue)
                await AssertRejected(matchId, "delivery", new { eventType = "Wicket", bowlerId = bowler, dismissalType = "Bowled" }, "select the next batter after a wicket");

            var innings = (await RecordDelivery(matchId, "Wicket", bowler, nextBatterId: next, dismissalType: "Bowled")).CurrentInnings!;
            innings.Wickets.Should().Be(wicket);
            innings.IsComplete.Should().Be(wicket == lastWicket);
            if (wicket < lastWicket)
                innings.Striker.Should().NotBeNull();
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GivenTheLastBall_WhenABatterIsOut_ThenNobodyComesIn(bool nextBatterChosen)
    {
        var (matchId, home, away) = await StartMatch("Last Ball Wicket Fixture", oversPerInnings: 1);
        for (var ball = 0; ball < 5; ball++)
            await RecordDelivery(matchId, "Runs", away[0], runs: 0);

        var innings = (await RecordDelivery(matchId, "Wicket", away[0], nextBatterId: nextBatterChosen ? home[2] : null, dismissalType: "Bowled")).CurrentInnings!;

        innings.IsComplete.Should().BeTrue();
        innings.Wickets.Should().Be(1);
        innings.BattingScorecard.Where(batter => batter.HasBatted).Select(batter => batter.PlayerId).Should().Equal(home[0], home[1]);
    }

    [Fact]
    public async Task GivenTheLastBall_WhenABatterReachesTheBallLimit_ThenNoNextBatterIsNeeded()
    {
        var (matchId, _, away) = await StartMatch("Last Ball Retirement Fixture", oversPerInnings: 1, withRules: rules => rules with { MaxBallsPerBatter = 6 });
        for (var ball = 0; ball < 5; ball++)
            await RecordDelivery(matchId, "Runs", away[0], runs: 0);

        (await RecordDelivery(matchId, "Runs", away[0], runs: 0)).CurrentInnings!.IsComplete.Should().BeTrue();
    }

    [Fact]
    public async Task GivenRunOutsAndWicketsOffExtras_WhenScored_ThenTheScoreStrikeAndExportAgree()
    {
        var (matchId, home, away) = await StartMatch("Run Out Fixture", oversPerInnings: 2);
        async Task<LiveInningsState> Record(object delivery) => (await PostLive(matchId, "delivery", delivery)).CurrentInnings!;
        Task Reject(object delivery, string message) => AssertRejected(matchId, "delivery", delivery, message);

        // The non-striker is run out going for a second run, and the striker keeps the strike.
        var state = await Record(new { eventType = "Wicket", bowlerId = away[0], runs = 1, dismissalType = "Run out", dismissedBatterId = home[1], nextBatterId = home[2], nextStrikerId = home[0], fielderId = away[1] });
        (state.Runs, state.Wickets, state.Overs).Should().Be((1, 1, "0.1"));
        (state.Striker!.PlayerId, state.Striker.Runs, state.NonStriker!.PlayerId).Should().Be((home[0], 1, home[2]));
        (await GetLive(matchId)).CurrentInnings!.Striker!.PlayerId.Should().Be(home[0]);

        state = await Record(new { eventType = "Runs", runs = 5 });
        (state.Runs, state.Striker!.PlayerId).Should().Be((6, home[2]));

        state = await Record(new { eventType = "Wide", dismissalType = "Stumped", nextBatterId = home[3], fielderId = away[1] });
        (state.Runs, state.Wickets, state.Overs, state.Striker!.PlayerId).Should().Be((7, 2, "0.2", home[3]));

        state = await Record(new { eventType = "NoBall", runs = 2, dismissalType = "Run out", nextBatterId = home[4], nextStrikerId = home[0] });
        (state.Runs, state.Wickets, state.Overs, state.Striker!.PlayerId).Should().Be((10, 3, "0.2", home[0]));

        state = await Record(new { eventType = "Bye", runs = 1, dismissalType = "Run out", dismissedBatterId = home[0], nextBatterId = home[5], nextStrikerId = home[5] });
        (state.Runs, state.Wickets, state.Overs, state.Striker!.PlayerId).Should().Be((11, 4, "0.3", home[5]));
        state.RecentDeliveries.Should().Equal("1+W", "5", "WD+W", "NB+2+W", "B+W");
        state.CurrentBowler!.PlayerId.Should().Be(away[0]);

        await Reject(new { eventType = "Wide", dismissalType = "Bowled", nextBatterId = home[6] }, "cannot be out bowled off this type of delivery");
        await Reject(new { eventType = "NoBall", dismissalType = "Stumped", nextBatterId = home[6] }, "cannot be out stumped off this type of delivery");
        await Reject(new { eventType = "Wicket", runs = 1, dismissalType = "Caught", nextBatterId = home[6] }, "runs cannot be recorded when a batter is out caught");
        await Reject(new { eventType = "Wicket", dismissalType = "Bowled", dismissedBatterId = home[4], nextBatterId = home[6] }, "the non-striker cannot be out bowled");
        await Reject(new { eventType = "Wicket", dismissalType = "Run out", dismissedBatterId = home[7], nextBatterId = home[6] }, "must be at the crease");
        await Reject(new { eventType = "Wicket", dismissalType = "Run out", nextBatterId = home[6], nextStrikerId = home[5] }, "facing the next ball must be at the crease");
        await Reject(new { eventType = "Runs", runs = 1, dismissedBatterId = home[5] }, "select how the batter was out");
        await Reject(new { eventType = "Runs", runs = 7 }, "runs must be between 0 and 6");

        var balls = (await GetCricsheet(matchId)).Innings[0].Overs.Single().Deliveries;
        balls.Select(ball => (ball.Runs!.Batter, ball.Runs.Extras, ball.Wickets.SingleOrDefault()?.PlayerOut)).Should().Equal(
            (1, 0, "Home Player 2"), (5, 0, null), (0, 1, "Home Player 3"), (2, 1, "Home Player 4"), (0, 1, "Home Player 1"));
        balls.Select(ball => (ball.Batter, ball.NonStriker)).Should().Equal(
            ("Home Player 1", "Home Player 2"), ("Home Player 1", "Home Player 3"), ("Home Player 3", "Home Player 1"),
            ("Home Player 4", "Home Player 1"), ("Home Player 1", "Home Player 5"));

        // Undoing a run out puts both batters back where they were.
        state = (await UndoLastDelivery(matchId)).CurrentInnings!;
        (state.Runs, state.Wickets, state.Striker!.PlayerId, state.NonStriker!.PlayerId).Should().Be((10, 3, home[0], home[4]));

        await PostLive(matchId, "control", new { action = "End", reason = "Rain" });
        using var import = new StringContent(await _httpClient.GetStringAsync($"/match/{matchId}/cricsheet"), Encoding.UTF8, "application/json");
        var created = await _httpClient.PostAsync("/match/cricsheet", import);
        created.StatusCode.Should().Be(System.Net.HttpStatusCode.OK, await created.Content.ReadAsStringAsync());
        using var body = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        (await ReadScorecards(body.RootElement.GetProperty("matchId").GetInt32())).Should().BeEquivalentTo(await ReadScorecards(matchId));
    }

    [Fact]
    public async Task GivenTheNonStrikerRetiresHurt_WhenScored_ThenTheStrikerStaysOnStrike()
    {
        var (matchId, home, away) = await StartMatch("Non Striker Retires Fixture");

        var state = (await PostLive(matchId, "delivery", new
        {
            eventType = "Wicket", bowlerId = away[0], dismissalType = "Retired hurt", dismissedBatterId = home[1], nextBatterId = home[2]
        })).CurrentInnings!;

        (state.Wickets, state.Overs, state.Striker!.PlayerId, state.NonStriker!.PlayerId).Should().Be((0, "0.0", home[0], home[2]));
    }

    [Fact]
    public async Task GivenOnlyARetiredHurtBatterIsLeft_WhenAWicketFallsWithNoNextBatter_ThenTheInningsEnds()
    {
        var ready = await CreateReadyMatch("Unable To Return Fixture", 1, playersPerSide: 3);
        var matchId = ready.Match.MatchId;
        var home = ready.HomeTeamSelections.Select(player => player.PlayerId).ToList();
        var bowler = ready.AwayTeamSelections[0].PlayerId;

        await StartInnings(matchId, home[0], home[1]);
        await RecordDelivery(matchId, "Wicket", bowler, nextBatterId: home[2], dismissalType: "Retired hurt");
        var innings = (await RecordDelivery(matchId, "Wicket", bowler, dismissalType: "Bowled")).CurrentInnings!;

        innings.IsComplete.Should().BeTrue();
        innings.Wickets.Should().Be(1);
    }

    [Fact]
    public async Task GivenADeliveryRequest_WhenItIsRepeated_ThenItIsRecordedOnce()
    {
        var (matchId, home, away) = await StartMatch("Repeated Delivery Fixture", oversPerInnings: 1);
        object Single(Guid requestId) => new { requestId, eventType = "Runs", runs = 1, bowlerId = away[0] };

        var first = Single(Guid.NewGuid());
        await PostLive(matchId, "delivery", first);
        var state = await PostLive(matchId, "delivery", first);
        (state.CurrentInnings!.Runs, state.CurrentInnings.Overs, state.CurrentInnings.Striker!.PlayerId).Should().Be((1, "0.1", home[1]));

        // Sent at the same moment, each still counts once. The next delivery is a different request.
        for (var ball = 2; ball <= 5; ball++)
        {
            var body = Single(Guid.NewGuid());
            await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => PostLive(matchId, "delivery", body)));
            (await GetLive(matchId)).CurrentInnings!.Runs.Should().Be(ball);
        }

        // The last ball ends the innings, but repeating it is not an error.
        var last = Single(Guid.NewGuid());
        await PostLive(matchId, "delivery", last);
        state = await PostLive(matchId, "delivery", last);
        (state.Match.Status, state.CurrentInnings!.Runs).Should().Be(("InningsBreak", 6));
        await StartInnings(matchId, away[0], away[1]);
        (await PostLive(matchId, "delivery", last)).CurrentInnings!.Runs.Should().Be(0);

        (await GetCricsheet(matchId)).Innings[0].Overs.Sum(over => over.Deliveries.Count).Should().Be(6);
    }

    [Fact]
    public async Task GivenTwoScorers_WhenTheyRecordTheSameBall_ThenOnlyOneIsKept()
    {
        var (matchId, _, away) = await StartMatch("Two Scorers Fixture", oversPerInnings: 2);

        for (var ball = 1; ball <= 5; ball++)
        {
            var afterDeliveryId = (await GetLive(matchId)).LastDeliveryId ?? 0;
            var responses = await Task.WhenAll(Enumerable.Range(0, 3).Select(async _ =>
            {
                using var content = TestHelpers.GetJsonStringContent(new { requestId = Guid.NewGuid(), afterDeliveryId, eventType = "Runs", runs = 1, bowlerId = away[0] });
                return (await _httpClient.PostAsync($"/match/{matchId}/live/delivery", content)).StatusCode;
            }));

            responses.Should().BeEquivalentTo(
                [System.Net.HttpStatusCode.OK, System.Net.HttpStatusCode.Conflict, System.Net.HttpStatusCode.Conflict]);
            (await GetLive(matchId)).CurrentInnings!.Runs.Should().Be(ball);
        }
    }

    [Fact]
    public async Task GivenDeliveriesSentAtOnce_WhenRecorded_ThenEveryRecordOfTheMatchAgrees()
    {
        var (matchId, _, away) = await StartMatch("Simultaneous Fixture", oversPerInnings: 2);

        await Task.WhenAll(Enumerable.Range(0, 6).Select(_ =>
            PostLive(matchId, "delivery", new { requestId = Guid.NewGuid(), eventType = "Runs", runs = 1, bowlerId = away[0] })));

        var innings = (await GetLive(matchId)).CurrentInnings!;
        (innings.Runs, innings.Overs, innings.RequiresBowlerSelection).Should().Be((6, "1.0", true));
        var overs = (await GetCricsheet(matchId)).Innings[0].Overs;
        overs.Single().Deliveries.Should().HaveCount(6);
    }

    [Fact]
    public async Task GivenAnUndoRequest_WhenItIsRepeated_ThenOneDeliveryIsRemoved()
    {
        var (matchId, _, away) = await StartMatch("Repeated Undo Fixture");
        for (var ball = 0; ball < 4; ball++)
            await RecordDelivery(matchId, "Runs", away[0], runs: 2);

        var before = await GetLive(matchId);
        var undo = new { deliveryId = before.LastDeliveryId };
        await PostLive(matchId, "undo", undo);
        var state = await PostLive(matchId, "undo", undo);
        state.CurrentInnings!.Runs.Should().Be(6);

        undo = new { deliveryId = state.LastDeliveryId };
        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => PostLive(matchId, "undo", undo)));
        state = await GetLive(matchId);
        state.CurrentInnings!.Runs.Should().Be(4);
        (await GetCricsheet(matchId)).Innings.Single().Overs.Single().Deliveries.Should().HaveCount(2);

        // Someone else has scored since this undo was chosen.
        undo = new { deliveryId = state.LastDeliveryId };
        await RecordDelivery(matchId, "Runs", away[0], runs: 2);
        await AssertRejected(matchId, "undo", undo, "the match has moved on since");

        undo = new { deliveryId = (await GetLive(matchId)).LastDeliveryId };
        await PostLive(matchId, "control", new { action = "End", reason = "Rain" });
        await AssertRejected(matchId, "undo", undo, "the match has been ended early since");
        await PostLive(matchId, "undo", new { reopen = true });
        state = await PostLive(matchId, "undo", new { reopen = true });
        (state.Match.Status, state.CurrentInnings!.Runs).Should().Be(("Live", 6));
    }

    [Fact]
    public async Task GivenAStartInningsRequest_WhenItIsRepeated_ThenThereIsOneInnings()
    {
        var ready = await CreateReadyMatch("Repeated Start Fixture", 1);
        var matchId = ready.Match.MatchId;
        var home = ready.HomeTeamSelections.Select(player => player.PlayerId).ToList();
        var start = new { strikerId = home[0], nonStrikerId = home[1] };

        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => PostLive(matchId, "innings", start)));
        (await PostLive(matchId, "innings", start)).Innings.Should().ContainSingle();

        await AssertRejected(matchId, "innings", new { strikerId = home[2], nonStrikerId = home[1] }, "complete the current innings");
        await RecordDelivery(matchId, "Runs", ready.AwayTeamSelections[0].PlayerId, runs: 1);
        await AssertRejected(matchId, "innings", start, "complete the current innings");
    }

    private Task<HttpResponseMessage> PutSetup(int matchId, SetupRequest setup)
        => _httpClient.PutAsync($"/match/{matchId}/setup", TestHelpers.GetJsonStringContent(setup));

    [Fact]
    public async Task GivenCustomRules_WhenScoring_ThenTheyAreApplied()
    {
        var (matchId, home, away) = await StartMatch("Custom Rules Fixture", withRules: rules => rules with
        {
            BallsPerOver = 4,
            WideRunsValue = 2,
            RebowlWides = false,
            BowlerOverLimit = 1,
            MaxBallsPerBatter = 3
        });

        // The wide is worth two, is not bowled again and is not a ball faced.
        var state = await RecordDelivery(matchId, "Wide", away[0]);
        (state.CurrentInnings!.Runs, state.CurrentInnings.Overs, state.CurrentInnings.Striker!.Balls).Should().Be((2, "0.1", 0));

        await RecordDelivery(matchId, "Runs", away[0], runs: 0);
        await RecordDelivery(matchId, "Runs", away[0], runs: 0);
        await AssertRejected(matchId, "delivery", new { eventType = "Runs", runs = 0, bowlerId = away[0] }, "select the next batter when a batter retires");

        state = await RecordDelivery(matchId, "Runs", away[0], runs: 0, nextBatterId: home[2]);
        (state.CurrentInnings!.Overs, state.CurrentInnings.Wickets).Should().Be(("1.0", 1));
        state.CurrentInnings.NonStriker!.PlayerId.Should().Be(home[2]);

        for (var ball = 0; ball < 4; ball++)
            await RecordDelivery(matchId, "Bye", away[1], runs: 1, nextBatterId: home[3]);

        await AssertDeliveryRejected(matchId, "Runs", away[0], "selected bowler has reached the over limit");
    }

    [Fact]
    public async Task GivenUnusableDeliveries_WhenScoring_ThenTheyAreRefusedAndNothingChanges()
    {
        var (matchId, home, away) = await StartMatch("Unusable Input Fixture");

        foreach (var eventType in new[] { "Wide", "NoBall", "Bye", "LegBye" })
            await AssertRejected(matchId, "delivery", new { eventType, runs = 11, bowlerId = away[0] }, "runs cannot be more than 10");

        await AssertRejected(matchId, "delivery",
            new { eventType = "Wicket", bowlerId = away[0], nextBatterId = home[2], dismissalType = "Banana" }, "unknown dismissal type");

        foreach (var fielderId in new[] { 0, home[4] })
        {
            await AssertRejected(matchId, "delivery",
                new { eventType = "Wicket", bowlerId = away[0], nextBatterId = home[2], dismissalType = "Caught", fielderId }, "fielders must be playing for the bowling side");
            await AssertRejected(matchId, "delivery",
                new { eventType = "Wicket", bowlerId = away[0], nextBatterId = home[2], dismissalType = "Run out", fielderId = away[1], secondFielderId = fielderId },
                "fielders must be playing for the bowling side");
        }

        (await GetLive(matchId)).CanUndo.Should().BeFalse();

        var state = await RecordDelivery(matchId, "Wide", away[0], runs: 10);
        state.CurrentInnings!.Runs.Should().Be(11);
        state = await RecordDelivery(matchId, "Wicket", away[0], nextBatterId: home[2], dismissalType: "caught", fielderId: away[1]);
        state.CurrentInnings!.Wickets.Should().Be(1);
    }

    [Theory]
    [InlineData("Pause", "Paused")]
    [InlineData("End", "Completed")]
    public async Task GivenAReason_WhenControllingAMatch_ThenTheLongestAllowedFits(string action, string status)
    {
        var (matchId, _, _) = await StartMatch("Long Reason Fixture");

        await AssertRejected(matchId, "control", new { action, reason = new string('x', 181) }, "");
        (await PostLive(matchId, "control", new { action, reason = new string('x', 180) })).Match.Status.Should().Be(status);
    }

    private async Task<(int MatchId, List<int> Home, List<int> Away)> StartMatch(
        string name, int oversPerInnings = 3, Func<SetupRequest, SetupRequest>? withRules = null)
    {
        var readyMatch = await CreateReadyMatch(name, oversPerInnings, withRules: withRules);
        var home = readyMatch.HomeTeamSelections.Select(player => player.PlayerId).ToList();
        var away = readyMatch.AwayTeamSelections.Select(player => player.PlayerId).ToList();

        await StartInnings(readyMatch.Match.MatchId, home[0], home[1]);
        return (readyMatch.Match.MatchId, home, away);
    }

    private async Task<LiveScoreResponse> PostLive(int matchId, string action, object body)
    {
        using var content = TestHelpers.GetJsonStringContent(body);
        var response = await _httpClient.PostAsync($"/match/{matchId}/live/{action}", content);
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return JsonSerializer.Deserialize<LiveScoreResponse>(await response.Content.ReadAsStringAsync(), _jsonSerializerOptions)!;
    }

    private async Task AssertRejected(int matchId, string action, object body, string expectedMessage)
    {
        using var content = TestHelpers.GetJsonStringContent(body);
        var response = await _httpClient.PostAsync($"/match/{matchId}/live/{action}", content);

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
        if (expectedMessage.Length > 0)
            (await response.Content.ReadAsStringAsync()).Should().Contain(expectedMessage);
    }

    /// <summary>The figures for each innings, without the names and IDs that an import changes.</summary>
    private async Task<List<object>> ReadScorecards(int matchId)
    {
        var summary = JsonSerializer.Deserialize<WebApi.Models.Matches.MatchSummaryResponse>(
            await _httpClient.GetStringAsync($"/match/{matchId}/summary"), _jsonSerializerOptions)!;

        return summary.Innings.Select(innings => (object)new
        {
            innings.Runs,
            innings.Wickets,
            innings.Overs,
            innings.Extras,
            Batting = innings.BattingScorecard.Select(batter => new { batter.Runs, batter.Balls, batter.Fours, batter.Sixes, batter.IsOut }).ToList(),
            Bowling = innings.BowlingScorecard.Select(bowler => new { bowler.Overs, bowler.Maidens, bowler.RunsConceded, bowler.Wickets }).ToList()
        }).ToList();
    }

    private async Task AssertDeliveryRejected(int matchId, string eventType, int bowlerId, string expectedMessage)
    {
        using var jsonContent = new StringContent(
            JsonSerializer.Serialize(new { eventType, runs = 1, bowlerId }), Encoding.UTF8, "application/json");
        var response = await _httpClient.PostAsync($"/match/{matchId}/live/delivery", jsonContent);

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain(expectedMessage);
    }

    private async Task<SetupResponse> CreateReadyMatch(string name, int oversPerInnings, int ballsPerOver = 6,
        string homeTeam = "Home Team", string awayTeam = "Away Team", bool sharedPlayerName = false, bool lastManStanding = false,
        Func<SetupRequest, SetupRequest>? withRules = null, int playersPerSide = 11)
    {
        var homeClubId = await CreateClub("Home Club");
        var awayClubId = await CreateClub("Away Club");
        var homeTeamId = await CreateTeam(homeTeam, homeClubId);
        var awayTeamId = await CreateTeam(awayTeam, awayClubId);
        var homePlayers = await CreatePlayers("Home", playersPerSide, homeClubId);
        // "Home Player 1" plays for both sides when the name is shared.
        var awayPlayers = await CreatePlayers(sharedPlayerName ? "Home" : "Away", playersPerSide, awayClubId);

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
            ballsPerOver,
            "female",
            lastManStanding,
            PlayersPerSide: playersPerSide);

        return await PostSetup(withRules?.Invoke(setupRequest) ?? setupRequest);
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
        string? dismissalType = null,
        int? fielderId = null,
        int? secondFielderId = null,
        string? noBallAdditionalType = null)
    {
        using var jsonContent = new StringContent(
            JsonSerializer.Serialize(new { eventType, runs, bowlerId, nextBatterId, dismissalType, fielderId, secondFielderId, noBallAdditionalType }),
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
