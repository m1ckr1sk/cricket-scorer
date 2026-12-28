using System.Data.Common;
using System.Reflection;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using WebApi.Entities;
using WebApi.Helpers;
using WebApi.Models.Matches;
using WebApi.Repositories;
using WebApi.Services;

namespace UnitTest;

public class AnalyticsServiceTest
{
    [Fact]
    public async Task GivenUnreadableMatch_WhenCalculatingStats_ThenItIsLoggedAndReported()
    {
        var logger = new RecordingLogger();
        var stats = await CreateService(logger, id =>
            id == 2 ? throw new InvalidOperationException("broken match") : Summary("2.0", 6, 12)).GetPlayerStats();

        stats.SkippedMatches.Should().ContainSingle();
        stats.SkippedMatches[0].MatchId.Should().Be(2);
        stats.SkippedMatches[0].Name.Should().Be("Match two");
        stats.Bowling.Single().Overs.Should().Be("2.0");
        logger.Entries.Should().ContainSingle(entry => entry.Level == LogLevel.Error && entry.Message.Contains("Match 2"));
    }

    [Theory]
    [InlineData("1.7", 8, "1.7", 8, "3.6", 4.8)]
    [InlineData("2.0", 8, "1.0", 6, "3.4", 4.91)]
    public async Task GivenOversThatAreNotSixBalls_WhenCalculatingStats_ThenBallsAreCountedCorrectly(
        string firstOvers, int firstLength, string secondOvers, int secondLength, string expectedOvers, double expectedEconomy)
    {
        var stats = await CreateService(new RecordingLogger(), id =>
            id == 1 ? Summary(firstOvers, firstLength, 9) : Summary(secondOvers, secondLength, 9)).GetPlayerStats();

        var bowler = stats.Bowling.Single();
        bowler.Overs.Should().Be(expectedOvers);
        bowler.Economy.Should().Be(expectedEconomy);
    }

    [Fact]
    public async Task GivenCalculatedStats_WhenRequestedAgain_ThenTheyAreRebuiltOnlyAfterAChange()
    {
        var version = "1";
        var reads = 0;
        var service = CreateService(new RecordingLogger(), _ => { reads++; return Summary("2.0", 6, 12); }, () => version);

        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Task.Run(service.GetPlayerStats)));
        reads.Should().Be(2, "each of the two matches is read once");

        version = "2";
        await service.GetPlayerStats();
        reads.Should().Be(4);
    }

    [Fact]
    public async Task GivenADatabaseFault_WhenCalculatingStats_ThenIncompleteStatsAreNotKept()
    {
        var isBroken = true;
        var service = CreateService(new RecordingLogger(), id =>
            id == 2 && isBroken ? throw new DatabaseFault() : Summary("1.0", 6, 12));

        await service.Invoking(s => s.GetPlayerStats()).Should().ThrowAsync<DatabaseFault>();
        isBroken = false;
        (await service.GetPlayerStats()).Bowling.Single().Overs.Should().Be("2.0");
    }

    private sealed class DatabaseFault : DbException;

    private static AnalyticsService CreateService(
        ILogger<AnalyticsService> logger, Func<int, MatchSummaryResponse> getSummary, Func<string>? getVersion = null)
    {
        IEnumerable<Match> matches =
        [
            new Match { MatchId = 1, Name = "Match one", Status = "Completed" },
            new Match { MatchId = 2, Name = "Match two", Status = "Completed" }
        ];

        return new AnalyticsService(
            Stub<IMatchRepository>.Create(
                ("GetAll", _ => Task.FromResult(matches)),
                ("GetStatisticsVersion", _ => Task.FromResult(getVersion?.Invoke() ?? "1"))),
            Stub<ILiveScoringService>.Create(("GetSummary", args => Task.FromResult(getSummary((int)args[0]!)))),
            Stub<IPlayerRepository>.Create(("GetAll", _ => Task.FromResult(Enumerable.Empty<Player>()))),
            new PlayerStatsCache(),
            logger);
    }

    private static MatchSummaryResponse Summary(string overs, int ballsPerOver, int runsConceded) => new()
    {
        Innings =
        [
            new InningsScorecardSummary
            {
                BallsPerOver = ballsPerOver,
                BowlingScorecard = [new LiveBowlerState { PlayerId = 1, PlayerName = "Bowler", Overs = overs, RunsConceded = runsConceded }]
            }
        ]
    };

    // Answers the given methods and fails on any other call.
    public class Stub<T> : DispatchProxy where T : class
    {
        private Dictionary<string, Func<object?[], object>> _handlers = [];

        public static T Create(params (string Method, Func<object?[], object> Handler)[] handlers)
        {
            var proxy = Create<T, Stub<T>>();
            ((Stub<T>)(object)proxy)._handlers = handlers.ToDictionary(entry => entry.Method, entry => entry.Handler);
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            return _handlers.TryGetValue(targetMethod!.Name, out var handler)
                ? handler(args ?? [])
                : throw new NotSupportedException(targetMethod.Name);
        }
    }

    private sealed class RecordingLogger : ILogger<AnalyticsService>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Entries.Add((logLevel, formatter(state, exception)));
    }
}
