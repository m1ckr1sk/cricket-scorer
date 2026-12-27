using FluentAssertions;
using WebApi.Entities;
using WebApi.Helpers;
using WebApi.Models.Matches;

namespace APITest;

public class LiveScoringEngineTest
{
    private const int Bowler = 21;

    [Fact]
    public void GivenNoBall_WhenScoring_ThenItCountsAsABallFacedButNotABallBowled()
    {
        var state = Compute([Ball(1, runs: 4, extras: "NoBall", extraRuns: 1)]).State;

        state.Striker!.Runs.Should().Be(4);
        state.Striker.Balls.Should().Be(1);
        state.Striker.StrikeRate.Should().Be(400);
        state.CurrentPartnership!.Balls.Should().Be(1);
        state.Overs.Should().Be("0.0");
    }

    [Theory]
    [InlineData(false, "0.0")]
    [InlineData(true, "0.1")]
    public void GivenWide_WhenScoring_ThenItIsNeverABallFaced(bool countsInOver, string expectedOvers)
    {
        var state = Compute([Ball(1, extras: "Wide", extraRuns: 1, legal: countsInOver)]).State;

        state.Striker!.Balls.Should().Be(0);
        state.CurrentPartnership!.Balls.Should().Be(0);
        state.Overs.Should().Be(expectedOvers);
    }

    [Theory]
    [InlineData("Bye", 1, 0)]
    [InlineData("LegBye", 1, 0)]
    [InlineData("Wide", 0, 1)]
    [InlineData("NoBall", 0, 1)]
    public void GivenOverWithOneExtra_WhenScoring_ThenOnlyBowlersExtrasSpoilTheMaiden(string extra, int maidens, int conceded)
    {
        var isBye = extra is "Bye" or "LegBye";
        var balls = Enumerable.Range(0, isBye ? 5 : 6).Select(_ => Ball(1))
            .Prepend(Ball(1, extras: extra, extraRuns: 1, legal: isBye));

        var bowler = Compute(balls).State.BowlingScorecard.Single();

        bowler.Overs.Should().Be("1.0");
        bowler.Maidens.Should().Be(maidens);
        bowler.RunsConceded.Should().Be(conceded);
    }

    [Fact]
    public void GivenByesOffANoBall_WhenScoring_ThenTheBowlerIsChargedOnlyForTheNoBall()
    {
        var state = Compute([Ball(1, extras: "NoBall", extraRuns: 3)]).State;

        state.Extras.Should().Be(3);
        state.BowlingScorecard.Single().RunsConceded.Should().Be(1);
    }

    [Fact]
    public void GivenRunOffTheBat_WhenOverEnds_ThenItIsNotAMaidenAndTheNextOverStartsAfresh()
    {
        var first = Enumerable.Range(0, 6).Select(ball => Ball(1, runs: ball == 0 ? 2 : 0));
        var second = Enumerable.Range(0, 6).Select(_ => Ball(2, bowler: 22));

        var bowlers = Compute(first.Concat(second)).State.BowlingScorecard;

        bowlers.Single(bowler => bowler.PlayerId == Bowler).Maidens.Should().Be(0);
        bowlers.Single(bowler => bowler.PlayerId == 22).Maidens.Should().Be(1);
    }

    [Theory]
    [InlineData("Retired hurt")]
    [InlineData("retired not out")]
    public void GivenRetiredHurt_WhenScoring_ThenNoWicketOrBallIsCountedAndTheBatterCanResume(string kind)
    {
        var computation = Compute([Ball(1, runs: 2), Retire(1, 3, kind)]);
        var state = computation.State;

        state.Wickets.Should().Be(0);
        state.FallOfWickets.Should().BeEmpty();
        state.Overs.Should().Be("0.1");
        state.Striker!.PlayerId.Should().Be(3);
        state.RecentDeliveries.Should().Equal("2", "RET");
        state.BowlingScorecard.Single().Wickets.Should().Be(0);

        var retired = state.BattingScorecard.Single(batter => batter.PlayerId == 1);
        (retired.IsOut, retired.Dismissal, retired.Runs, retired.Balls).Should().Be((false, kind, 2, 1));

        // Batters yet to bat are offered first.
        computation.RemainingBatters.First().Should().Be(4);
        computation.RemainingBatters.Last().Should().Be(1);
    }

    [Fact]
    public void GivenRetiredHurtBatter_WhenTheyResume_ThenTheirInningsContinuesAndTheyCanBeOut()
    {
        var resumed = new[] { Ball(1, runs: 2), Retire(1, 3), Wicket(3, 1), Ball(1, runs: 4) };
        var computation = Compute(resumed);

        var batter = computation.State.Striker!;
        (batter.PlayerId, batter.Runs, batter.Balls, batter.IsOut, batter.Dismissal).Should().Be((1, 6, 2, false, null));
        computation.State.Wickets.Should().Be(1);
        computation.RemainingBatters.Should().NotContain(1).And.NotContain(3);

        var afterDismissal = Compute(resumed.Append(Wicket(1, 4)));
        afterDismissal.State.Wickets.Should().Be(2);
        afterDismissal.State.BattingScorecard.Single(entry => entry.PlayerId == 1).IsOut.Should().BeTrue();
        afterDismissal.RemainingBatters.Should().NotContain(1);
    }

    [Fact]
    public void GivenRetirementBetweenOvers_WhenScoring_ThenTheNextBowlerIsStillToBeChosen()
    {
        var over = Enumerable.Range(0, 6).Select(_ => Ball(1));

        var state = Compute(over.Append(Retire(2, 3, bowler: 22))).State;

        state.RequiresBowlerSelection.Should().BeTrue();
        state.PreviousBowlerId.Should().Be(Bowler);
        state.BowlingScorecard.Should().ContainSingle().Which.Maidens.Should().Be(1);
        state.Striker!.PlayerId.Should().Be(3);
    }

    [Fact]
    public void GivenOnlyRetiredHurtBattersLeft_WhenNobodyReturns_ThenTheInningsEnds()
    {
        // Three a side: one retires hurt, then a wicket leaves one batter without a partner.
        var hurt = new[] { Ball(1), Retire(1, 3) };

        var returned = Compute(hurt.Append(Wicket(3, 1)), playersPerSide: 3).State;
        returned.IsComplete.Should().BeFalse();
        returned.Striker!.PlayerId.Should().Be(1);

        var unableToReturn = Compute(hurt.Append(Wicket(3, null)), playersPerSide: 3).State;
        unableToReturn.IsComplete.Should().BeTrue();
        unableToReturn.Wickets.Should().Be(1);

        var lastManStanding = Compute(hurt.Append(Wicket(3, null)), playersPerSide: 3, lastManStanding: true).State;
        lastManStanding.IsComplete.Should().BeFalse();
        lastManStanding.Striker!.PlayerId.Should().Be(2);
    }

    [Theory]
    [InlineData("Bowled", 1)]
    [InlineData("Run out", 0)]
    [InlineData("Retired out", 0)]
    public void GivenDismissal_WhenScoring_ThenItIsAWicketAndOnlySomeAreTheBowlers(string kind, int bowlerWickets)
    {
        var state = Compute([Wicket(1, 3, kind)]).State;

        state.Wickets.Should().Be(1);
        state.BowlingScorecard.Single().Wickets.Should().Be(bowlerWickets);
    }

    private static BallDelivery Ball(int batter, int runs = 0, string? extras = null, int extraRuns = 0, bool? legal = null, int bowler = Bowler) => new()
    {
        BatsmanId = batter,
        BowlerId = bowler,
        RunsScored = runs,
        Extras = extras,
        ExtraRuns = extraRuns,
        IsLegalDelivery = legal ?? extras is not ("Wide" or "NoBall")
    };

    private static BallDelivery Wicket(int batter, int? next, string kind = "Bowled") => new()
    {
        BatsmanId = batter,
        BowlerId = Bowler,
        IsLegalDelivery = true,
        DismissalType = kind,
        DismissedBatsmanId = batter,
        IncomingBatterId = next
    };

    private static BallDelivery Retire(int batter, int? next, string kind = "Retired hurt", int bowler = Bowler) => new()
    {
        BatsmanId = batter,
        BowlerId = bowler,
        IsLegalDelivery = false,
        DismissalType = kind,
        DismissedBatsmanId = batter,
        IncomingBatterId = next
    };

    private static LiveScoringEngine.Computation Compute(
        IEnumerable<BallDelivery> deliveries, int playersPerSide = 11, bool lastManStanding = false)
    {
        var batters = Enumerable.Range(1, playersPerSide).ToList();
        var players = batters.Concat([Bowler, 22]).ToDictionary(id => id, id => new Player { PlayerId = id, Name = $"Player {id}" });

        return LiveScoringEngine.Compute(
            new MatchInnings { InningsNumber = 1, OpeningStrikerPlayerId = 1, OpeningNonStrikerPlayerId = 2 },
            deliveries.ToList(),
            batters.Select(id => new MatchTeamSelection { PlayerId = id, IsPlayingXi = true }).ToList(),
            players,
            "Home",
            "Away",
            oversPerInnings: 20,
            ballsPerOver: 6,
            wideRunsValue: 1,
            noBallRunsValue: 1,
            playersPerSide,
            lastManStanding,
            targetRuns: null);
    }
}
