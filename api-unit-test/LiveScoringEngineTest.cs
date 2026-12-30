using FluentAssertions;
using WebApi.Entities;
using WebApi.Helpers;
using WebApi.Models.Matches;

namespace UnitTest;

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

    [Theory]
    [InlineData(null, 0, 0, 1)]
    [InlineData(null, 1, 0, 2)]
    [InlineData(null, 2, 0, 1)]
    [InlineData(null, 3, 0, 2)]
    [InlineData(null, 4, 0, 1)]
    [InlineData("Bye", 0, 1, 2)]
    [InlineData("Bye", 0, 2, 1)]
    [InlineData("LegBye", 0, 1, 2)]
    [InlineData("LegBye", 0, 4, 1)]
    [InlineData("Wide", 0, 1, 1)]
    [InlineData("Wide", 0, 2, 2)]
    [InlineData("Wide", 0, 3, 1)]
    [InlineData("NoBall", 0, 1, 1)]
    [InlineData("NoBall", 1, 1, 2)]
    [InlineData("NoBall", 0, 2, 2)]
    [InlineData("NoBall", 0, 3, 1)]
    public void GivenDelivery_WhenBattersRun_ThenOnlyCompletedRunsRotateTheStrike(string? extras, int runs, int extraRuns, int striker)
    {
        var state = Compute([Ball(1, runs, extras, extraRuns)]).State;

        state.Striker!.PlayerId.Should().Be(striker);
        state.NonStriker!.PlayerId.Should().Be(3 - striker);
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(1, 1)]
    public void GivenLastBallOfTheOver_WhenScoring_ThenTheEndsChange(int runsOffLastBall, int striker)
    {
        var state = Compute(Dots(5).Append(Ball(1, runs: runsOffLastBall))).State;

        state.Overs.Should().Be("1.0");
        state.RequiresBowlerSelection.Should().BeTrue();
        state.Striker!.PlayerId.Should().Be(striker);
    }

    [Theory]
    [InlineData(null, 1)]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 1)]
    public void GivenAChosenStriker_WhenTheyAreAtTheCrease_ThenTheyFaceNext(int? chosen, int striker)
    {
        var state = Compute([Ball(1)], chosenStrikerId: chosen).State;

        state.Striker!.PlayerId.Should().Be(striker);
        state.NonStriker!.PlayerId.Should().Be(3 - striker);
        state.BattingScorecard.Single(batter => batter.IsOnStrike).PlayerId.Should().Be(striker);
    }

    [Fact]
    public void GivenStrikeWasChangedEarlier_WhenScoring_ThenTheBatterWhoFacedKeepsTheStrikeAndCanBeOut()
    {
        Compute([Ball(1), Ball(2)]).State.Striker!.PlayerId.Should().Be(2);

        var state = Compute([Ball(1), Ball(2), Wicket(2, 3)]).State;
        state.Striker!.PlayerId.Should().Be(3);
        state.NonStriker!.PlayerId.Should().Be(1);
    }

    [Fact]
    public void GivenWicketOnTheLastBall_WhenTheOverEnds_ThenTheNewBatterIsNotOnStrike()
    {
        var state = Compute(Dots(5).Append(Wicket(1, 3))).State;

        state.Striker!.PlayerId.Should().Be(2);
        state.NonStriker!.PlayerId.Should().Be(3);
        state.FallOfWickets.Single().Over.Should().Be("1.0");
    }

    [Theory]
    [InlineData("Bye", 2, 0, "B2")]
    [InlineData("LegBye", 1, 0, "LB")]
    [InlineData("Wide", 3, 3, "WD3")]
    [InlineData("NoBall", 1, 1, "NB")]
    [InlineData("NoBall", 3, 1, "NB+B2")]
    public void GivenExtras_WhenScoring_ThenTheyCountForTheTeamButNotTheBatter(string extras, int extraRuns, int conceded, string label)
    {
        var state = Compute([Ball(1, extras: extras, extraRuns: extraRuns)]).State;

        (state.Runs, state.Extras).Should().Be((extraRuns, extraRuns));
        state.CurrentPartnership!.Runs.Should().Be(extraRuns);
        state.BattingScorecard.Sum(batter => batter.Runs).Should().Be(0);
        state.BowlingScorecard.Single().RunsConceded.Should().Be(conceded);
        state.RecentDeliveries.Should().Equal(label);
    }

    [Fact]
    public void GivenCustomExtraValues_WhenScoring_ThenThePenaltyIsNotTreatedAsRunsTaken()
    {
        var wide = Compute([Ball(1, extras: "Wide", extraRuns: 3)], wideRunsValue: 3).State;
        (wide.Runs, wide.Striker!.PlayerId).Should().Be((3, 1));

        var noBall = Compute([Ball(1, extras: "NoBall", extraRuns: 2)], noBallRunsValue: 2).State;
        (noBall.Runs, noBall.Striker!.PlayerId).Should().Be((2, 1));
        noBall.RecentDeliveries.Should().Equal("NB");

        var noBallAndBye = Compute([Ball(1, extras: "NoBall", extraRuns: 3)], noBallRunsValue: 2).State;
        (noBallAndBye.Runs, noBallAndBye.Striker!.PlayerId).Should().Be((3, 2));
        noBallAndBye.BowlingScorecard.Single().RunsConceded.Should().Be(2);
        noBallAndBye.RecentDeliveries.Should().Equal("NB+B1");
    }

    [Fact]
    public void GivenCustomOverLength_WhenScoring_ThenOversAndRatesUseIt()
    {
        var sixBalls = Compute(Dots(5).Append(Ball(1, runs: 4)), ballsPerOver: 8).State;
        (sixBalls.Overs, sixBalls.LegalBallsInCurrentOver, sixBalls.RequiresBowlerSelection).Should().Be(("0.6", 6, false));

        var eightBalls = Compute(Dots(7).Append(Ball(1, runs: 4)), ballsPerOver: 8, oversPerInnings: 2, targetRuns: 13).State;
        (eightBalls.Overs, eightBalls.RequiresBowlerSelection).Should().Be(("1.0", true));
        eightBalls.CurrentRunRate.Should().Be(4);
        eightBalls.RequiredRunRate.Should().Be(9);
        eightBalls.BowlingScorecard.Single().Economy.Should().Be(4);
    }

    [Fact]
    public void GivenAllOversBowled_WhenScoring_ThenTheInningsEnds()
    {
        Compute(Dots(5), oversPerInnings: 1).State.IsComplete.Should().BeFalse();

        var extraBall = Dots(5).Append(Ball(1, extras: "Wide", extraRuns: 1));
        Compute(extraBall, oversPerInnings: 1).State.IsComplete.Should().BeFalse();

        var state = Compute(Dots(6), oversPerInnings: 1).State;
        state.IsComplete.Should().BeTrue();
        state.RequiresBowlerSelection.Should().BeFalse();
        state.CurrentPartnership.Should().BeNull();
    }

    [Theory]
    [InlineData(4, false)]
    [InlineData(6, true)]
    public void GivenTarget_WhenItIsReached_ThenTheInningsEnds(int runs, bool isComplete)
    {
        var state = Compute([Ball(1, runs: runs)], targetRuns: 5).State;

        state.IsComplete.Should().Be(isComplete);
        (state.RequiredRunRate == null).Should().Be(isComplete);
    }

    [Fact]
    public void GivenSmallSide_WhenWicketsFall_ThenOneBatterIsLeftNotOutUnlessTheLastStandsAlone()
    {
        BallDelivery[] twoWickets = [Wicket(1, 3), Wicket(3, null)];

        Compute(twoWickets.Take(1), playersPerSide: 3).State.IsComplete.Should().BeFalse();
        Compute(twoWickets, playersPerSide: 3).State.IsComplete.Should().BeTrue();

        // The last batter keeps the strike after a single.
        var alone = Compute(twoWickets.Append(Ball(2, runs: 1)), playersPerSide: 3, lastManStanding: true).State;
        alone.IsComplete.Should().BeFalse();
        (alone.Striker!.PlayerId, alone.Striker.Runs).Should().Be((2, 1));
        alone.NonStriker.Should().BeNull();

        var allOut = Compute(twoWickets.Append(Wicket(2, null)), playersPerSide: 3, lastManStanding: true).State;
        (allOut.Wickets, allOut.IsComplete).Should().Be((3, true));
    }

    [Fact]
    public void GivenWicket_WhenScoring_ThenItIsRecordedAndANewPartnershipStarts()
    {
        var computation = Compute([Ball(1, runs: 4), Wicket(1, 3), Ball(3, runs: 2)]);
        var state = computation.State;

        var fall = state.FallOfWickets.Should().ContainSingle().Subject;
        (fall.WicketNumber, fall.Score, fall.PlayerName, fall.Over).Should().Be((1, 4, "Player 1", "0.2"));
        (state.CurrentPartnership!.Batters, state.CurrentPartnership.Runs, state.CurrentPartnership.Balls)
            .Should().Be(("Player 3 / Player 2", 2, 1));
        state.BattingScorecard.Single(batter => batter.PlayerId == 1).IsOut.Should().BeTrue();
        computation.RemainingBatters.Should().Equal(4, 5, 6, 7, 8, 9, 10, 11);
        state.RecentDeliveries.Should().Equal("4", "W", "2");
    }

    [Theory]
    [InlineData("Bowled", null, null, "b Player 21")]
    [InlineData("LBW", null, null, "lbw b Player 21")]
    [InlineData("Caught", 22, null, "c Player 22 b Player 21")]
    [InlineData("Caught and bowled", null, null, "c & b Player 21")]
    [InlineData("Stumped", 22, null, "st Player 22 b Player 21")]
    [InlineData("Run out", 22, Bowler, "run out (Player 22/Player 21)")]
    [InlineData("Run out", 22, null, "run out (Player 22)")]
    [InlineData("Run out", null, null, "run out")]
    [InlineData("Hit wicket", null, null, "Hit wicket")]
    public void GivenDismissal_WhenScoring_ThenTheScorecardDescribesIt(string kind, int? fielder, int? secondFielder, string expected)
    {
        var wicket = Wicket(1, 3, kind);
        (wicket.FielderId, wicket.SecondFielderId) = (fielder, secondFielder);

        Compute([wicket]).State.BattingScorecard.Single(batter => batter.PlayerId == 1).Dismissal.Should().Be(expected);
    }

    [Fact]
    public void GivenManyDeliveries_WhenScoring_ThenOnlyTheLastTenLabelsAreKept()
    {
        var state = Compute(Dots(6).Concat(Enumerable.Range(0, 6).Select(_ => Ball(2, runs: 2, bowler: 22)))).State;

        state.RecentDeliveries.Should().Equal("•", "•", "|", "2", "2", "2", "2", "2", "2", "|");
    }

    [Fact]
    public void GivenBattersChosenOutOfOrder_WhenScoring_ThenTheCardIsInTheOrderTheyCameIn()
    {
        var deliveries = new List<BallDelivery> { Ball(7), Wicket(7, 5), Retire(3, 9), Wicket(9, 3), Wicket(5, 11) };
        void ShouldStart(int count, params int[] batted)
        {
            var card = Compute(deliveries.Take(count), openingStriker: 7, openingNonStriker: 3, chosenStrikerId: 3).State.BattingScorecard;
            card.Where(batter => batter.HasBatted).Select(batter => batter.PlayerId).Should().Equal(batted);
            card.Select(batter => batter.PlayerId).Should().Equal(batted.Concat(Enumerable.Range(1, 11).Except(batted)));
        }

        // Putting the other opener on strike does not move them up.
        ShouldStart(0, 7, 3);
        ShouldStart(1, 7, 3);
        ShouldStart(2, 7, 3, 5);
        ShouldStart(3, 7, 3, 5, 9);
        // Player 3 returns after retiring hurt.
        ShouldStart(4, 7, 3, 5, 9);
        ShouldStart(5, 7, 3, 5, 9, 11);

        // The batters still to come are offered in the order they were selected.
        Compute(deliveries, openingStriker: 7, openingNonStriker: 3).RemainingBatters.Should().Equal(1, 2, 4, 6, 8, 10);
    }

    private static IEnumerable<BallDelivery> Dots(int count) => Enumerable.Range(0, count).Select(_ => Ball(1));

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
        IEnumerable<BallDelivery> deliveries, int playersPerSide = 11, bool lastManStanding = false, int oversPerInnings = 20,
        int ballsPerOver = 6, int wideRunsValue = 1, int noBallRunsValue = 1, int? targetRuns = null, int? chosenStrikerId = null,
        int openingStriker = 1, int openingNonStriker = 2)
    {
        var batters = Enumerable.Range(1, playersPerSide).ToList();
        var players = batters.Concat([Bowler, 22]).ToDictionary(id => id, id => new Player { PlayerId = id, Name = $"Player {id}" });

        return LiveScoringEngine.Compute(
            new MatchInnings { InningsNumber = 1, OpeningStrikerPlayerId = openingStriker, OpeningNonStrikerPlayerId = openingNonStriker },
            deliveries.ToList(),
            batters.Select(id => new MatchTeamSelection { PlayerId = id, IsPlayingXi = true }).ToList(),
            players,
            "Home",
            "Away",
            oversPerInnings,
            ballsPerOver,
            wideRunsValue,
            noBallRunsValue,
            playersPerSide,
            lastManStanding,
            targetRuns,
            chosenStrikerId);
    }
}
