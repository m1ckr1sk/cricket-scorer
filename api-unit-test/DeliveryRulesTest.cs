using FluentAssertions;
using WebApi.Entities;
using WebApi.Helpers;
using WebApi.Models.Matches;

namespace UnitTest;

public class DeliveryRulesTest
{
    private const int BattingTeam = 1;
    private const int BowlingTeam = 2;
    // Batters are 1 to 4, with 1 and 2 opening. Bowlers are 21 to 24.
    private const int Bowler = 21;

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public void GivenRuns_WhenCreating_ThenTheStrikerScoresThem(int runs)
    {
        var delivery = Create(new() { EventType = " runs ", Runs = runs, BowlerId = Bowler });

        delivery.Should().BeEquivalentTo(new BallDelivery
        {
            InningsId = 1, OverNumber = 1, BallNumber = 1, BatsmanId = 1, BowlerId = Bowler, RunsScored = runs, IsLegalDelivery = true
        });
    }

    [Theory]
    [InlineData("Runs", null, "runs must be between 0 and 6")]
    [InlineData("Runs", -1, "runs must be between 0 and 6")]
    [InlineData("Runs", 7, "runs must be between 0 and 6")]
    [InlineData("Bye", 0, "extra runs must be at least 1")]
    [InlineData("LegBye", 11, "extra runs cannot be more than 10")]
    [InlineData("Wide", -1, "additional runs cannot be negative")]
    [InlineData("NoBall", 11, "additional runs cannot be more than 10")]
    [InlineData("Declare", 0, "unsupported scoring event type")]
    public void GivenAnImpossibleScore_WhenCreating_ThenItIsRefused(string eventType, int? runs, string message)
    {
        Refusal(new() { EventType = eventType, Runs = runs, BowlerId = Bowler }).Should().Be(message);
    }

    [Theory]
    [InlineData("Wide", 2, null, "Wide", 0, 4, false)]
    [InlineData("NoBall", 4, "Runs", "NoBall", 4, 3, false)]
    [InlineData("NoBall", 4, "Byes", "NoBall", 0, 7, false)]
    [InlineData("Bye", null, null, "Bye", 0, 1, true)]
    [InlineData("LegBye", 3, null, "LegBye", 0, 3, true)]
    [InlineData("NOBALL ", 4, "byes", "NoBall", 0, 7, false)]
    public void GivenAnExtra_WhenCreating_ThenTheMatchRulesSetItsValue(
        string eventType, int? runs, string? noBallType, string extras, int batterRuns, int extraRuns, bool isLegal)
    {
        var rules = new MatchRulesSettings { WideRunsValue = 2, NoBallRunsValue = 3 };

        var delivery = Create(new() { EventType = eventType, Runs = runs, NoBallAdditionalType = noBallType, BowlerId = Bowler }, rules);

        (delivery.Extras, delivery.RunsScored, delivery.ExtraRuns, delivery.IsLegalDelivery)
            .Should().Be((extras, batterRuns, extraRuns, isLegal));
    }

    [Theory]
    [InlineData("Wide")]
    [InlineData("NoBall")]
    public void GivenExtrasBowledAgainInTheLastOverOnly_WhenCreating_ThenEarlierOnesCountAsBalls(string eventType)
    {
        var rules = new MatchRulesSettings
        {
            RebowlWides = false, RebowlWidesInLastOverOnly = true, RebowlNoBalls = false, RebowlNoBallsInLastOverOnly = true
        };
        var request = new RecordDeliveryRequest { EventType = eventType, BowlerId = Bowler + 1 };

        Create(request, rules, oversPerInnings: 2).IsLegalDelivery.Should().BeTrue();
        Create(request, rules, Dots(6), oversPerInnings: 2).IsLegalDelivery.Should().BeFalse();
    }

    [Fact]
    public void GivenAWicket_WhenCreating_ThenTheBatterFieldersAndNextBatterAreKept()
    {
        var delivery = Create(new()
        {
            EventType = "Wicket", DismissalType = "run OUT", Runs = 1, DismissedBatterId = 2, NextBatterId = 3,
            FielderId = 22, SecondFielderId = 23, BowlerId = Bowler
        });

        (delivery.DismissalType, delivery.DismissedBatsmanId, delivery.IncomingBatterId, delivery.RunsScored, delivery.FielderId, delivery.SecondFielderId)
            .Should().Be(("Run out", 2, 3, 1, 22, 23));
    }

    [Fact]
    public void GivenARetirementBetweenBalls_WhenCreating_ThenItIsNotABall()
    {
        var delivery = Create(new() { EventType = "Wicket", DismissalType = "Retired hurt", NextBatterId = 3, BowlerId = Bowler });

        LiveScoringEngine.IsBall(delivery).Should().BeFalse();
    }

    [Theory]
    [InlineData("Wicket", "Fell over", null, 3, null, "unknown dismissal type")]
    [InlineData("Wide", "Bowled", null, 3, null, "a batter cannot be out bowled off this type of delivery")]
    [InlineData("Wicket", "Bowled", 1, 3, null, "runs cannot be recorded when a batter is out bowled")]
    [InlineData("Wicket", "Bowled", null, 3, 2, "the non-striker cannot be out bowled")]
    [InlineData("Wicket", "Run out", null, 3, 4, "the batter who is out must be at the crease")]
    [InlineData("Wicket", "Bowled", null, null, null, "select the next batter after a wicket")]
    [InlineData("Wicket", "Retired hurt", null, null, null, "select the next batter when a batter retires")]
    [InlineData("Wicket", "Bowled", null, 2, null, "selected incoming batter is not part of the active lineup")]
    [InlineData("Runs", null, 1, null, 1, "select how the batter was out")]
    public void GivenAnImpossibleDismissal_WhenCreating_ThenItIsRefused(
        string eventType, string? kind, int? runs, int? nextBatter, int? batterOut, string message)
    {
        Refusal(new()
        {
            EventType = eventType, DismissalType = kind, Runs = runs, NextBatterId = nextBatter, DismissedBatterId = batterOut, BowlerId = Bowler
        }).Should().Be(message);
    }

    [Fact]
    public void GivenAFielderFromTheBattingSide_WhenCreating_ThenItIsRefused()
    {
        Refusal(new() { EventType = "Wicket", DismissalType = "Caught", FielderId = 3, NextBatterId = 3, BowlerId = Bowler })
            .Should().Be("fielders must be playing for the bowling side");
    }

    [Fact]
    public void GivenTheLastWicket_WhenCreating_ThenNobodyComesIn()
    {
        var deliveries = new[] { Wicket(1, next: 3), Wicket(3, next: 4) };

        Create(new() { EventType = "Wicket", NextBatterId = 1, BowlerId = Bowler }, deliveries: deliveries).IncomingBatterId.Should().BeNull();
    }

    [Fact]
    public void GivenANextStrikerWhoIsNotIn_WhenCreating_ThenItIsRefused()
    {
        Refusal(new() { EventType = "Runs", Runs = 1, NextStrikerId = 3, BowlerId = Bowler })
            .Should().Be("the batter facing the next ball must be at the crease");
    }

    [Theory]
    [InlineData(null, "select the current bowler before recording the next delivery")]
    [InlineData(1, "selected bowler is not part of the bowling XI")]
    [InlineData(Bowler, "select a different bowler to start the next over")]
    public void GivenANewOver_WhenTheBowlerCannotBowlIt_ThenItIsRefused(int? bowler, string message)
    {
        Refusal(new() { EventType = "Runs", Runs = 0, BowlerId = bowler }, deliveries: Dots(6)).Should().Be(message);
    }

    [Fact]
    public void GivenAnOverInProgress_WhenCreating_ThenItsBowlerCarriesOn()
    {
        var delivery = Create(new() { EventType = "Runs", Runs = 0 }, deliveries: Dots(2));

        (delivery.BowlerId, delivery.OverNumber, delivery.BallNumber).Should().Be((Bowler, 1, 3));
        Refusal(new() { EventType = "Runs", Runs = 0, BowlerId = Bowler + 1 }, deliveries: Dots(2))
            .Should().Be("the current over is already in progress with a different bowler");
    }

    [Fact]
    public void GivenAnOverLimit_WhenABowlerHasReachedIt_ThenTheyCannotBowlAgain()
    {
        var deliveries = Dots(6).Concat(Dots(6, Bowler + 1)).ToArray();
        var request = new RecordDeliveryRequest { EventType = "Runs", Runs = 0, BowlerId = Bowler };

        Refusal(request, new() { BowlerOverLimit = 1 }, deliveries).Should().Be("selected bowler has reached the over limit");
        Create(request, new() { BowlerOverLimit = 2 }, deliveries).OverNumber.Should().Be(3);
    }

    [Theory]
    [InlineData(2, null, 0, "Retired out (max balls reached)")]
    [InlineData(null, 4, 4, "Retired out (max runs reached)")]
    [InlineData(2, 4, 4, "Retired out (max balls and max runs reached)")]
    [InlineData(3, 5, 4, null)]
    public void GivenABatterLimit_WhenTheStrikerReachesIt_ThenTheyRetire(int? maxBalls, int? maxRuns, int runs, string? details)
    {
        var rules = new MatchRulesSettings { MaxBallsPerBatter = maxBalls, MaxRunsPerBatter = maxRuns };

        var delivery = Create(new() { EventType = "Runs", Runs = runs, NextBatterId = 3 }, rules, Dots(1));

        delivery.OtherDetails.Should().Be(details);
        (delivery.DismissalType, delivery.DismissedBatsmanId, delivery.IncomingBatterId)
            .Should().Be(details == null ? (null, null, null) : ("Retired out", 1, 3));
    }

    [Fact]
    public void GivenABatterLimit_WhenItIsReachedOnAWide_ThenNoBallWasFaced()
    {
        Create(new() { EventType = "Wide" }, new() { MaxBallsPerBatter = 2 }, Dots(1)).DismissalType.Should().BeNull();
    }

    [Fact]
    public void GivenACompleteInnings_WhenCreating_ThenItIsRefused()
    {
        Refusal(new() { EventType = "Runs", Runs = 0, BowlerId = Bowler + 1 }, deliveries: Dots(6), oversPerInnings: 1)
            .Should().Be("the current innings is already complete");
    }

    private static string Refusal(
        RecordDeliveryRequest request, MatchRulesSettings? rules = null, BallDelivery[]? deliveries = null, int oversPerInnings = 5)
    {
        var create = () => Create(request, rules, deliveries, oversPerInnings);
        return create.Should().Throw<AppException>().Which.Message;
    }

    private static BallDelivery Create(
        RecordDeliveryRequest request, MatchRulesSettings? rules = null, BallDelivery[]? deliveries = null, int oversPerInnings = 5)
    {
        rules ??= new MatchRulesSettings();
        rules.PlayersPerSide = 4;
        var batters = Enumerable.Range(1, 4).ToList();
        var bowlers = Enumerable.Range(21, 4).ToList();
        var innings = new MatchInnings
        {
            InningsId = 1, InningsNumber = 1, BattingTeamId = BattingTeam, BowlingTeamId = BowlingTeam,
            OpeningStrikerPlayerId = 1, OpeningNonStrikerPlayerId = 2
        };
        MatchTeamSelection Pick(int team, int player) => new() { TeamId = team, PlayerId = player, IsPlayingXi = true };

        var context = new LiveContext(
            new Match { HomeTeamId = BattingTeam, AwayTeamId = BowlingTeam, OversPerInnings = oversPerInnings, MatchRules = rules },
            [.. batters.Select(player => Pick(BattingTeam, player)), .. bowlers.Select(player => Pick(BowlingTeam, player))],
            [innings],
            new() { [1] = [.. deliveries ?? []] },
            new() { [BattingTeam] = new Team { Name = "Batting" }, [BowlingTeam] = new Team { Name = "Bowling" } },
            batters.Concat(bowlers).ToDictionary(player => player, player => new Player { PlayerId = player, Name = $"Player {player}" }));

        return DeliveryRules.Create(context, innings, request);
    }

    private static BallDelivery[] Dots(int count, int bowler = Bowler) => Enumerable.Range(0, count)
        .Select(_ => new BallDelivery { BatsmanId = bowler == Bowler ? 1 : 2, BowlerId = bowler, IsLegalDelivery = true })
        .ToArray();

    private static BallDelivery Wicket(int batter, int next) => new()
    {
        BatsmanId = batter, BowlerId = Bowler, IsLegalDelivery = true, DismissalType = "Bowled", DismissedBatsmanId = batter, IncomingBatterId = next
    };
}
