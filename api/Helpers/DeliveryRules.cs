using WebApi.Entities;
using WebApi.Models.Matches;

namespace WebApi.Helpers;

/// <summary>Checks a delivery the scorer has sent against the laws and the match rules, without saving it.</summary>
internal static class DeliveryRules
{
    /// <summary>More than batters can realistically run off one ball, even with overthrows.</summary>
    private const int MaxExtraRuns = 10;

    /// <summary>The delivery to save, or an <see cref="AppException"/> that says why it is not allowed.</summary>
    public static BallDelivery Create(LiveContext context, MatchInnings innings, RecordDeliveryRequest model)
    {
        var rules = context.Match.MatchRules;
        var oversPerInnings = context.Match.OversPerInnings ?? 20;
        var deliveries = context.DeliveriesByInnings[innings.InningsId];
        var computation = context.Compute(innings, deliveries, innings.StrikerPlayerId);

        if (computation.State.IsComplete)
            throw new AppException("the current innings is already complete");

        var striker = computation.State.Striker?.PlayerId
            ?? throw new AppException("the current innings does not have an active striker");

        var bowlingLineup = context.GetPlayingXi(innings.BowlingTeamId).Select(selection => selection.PlayerId).ToHashSet();
        var bowlerId = ResolveBowlerId(model, computation, bowlingLineup, rules);
        var delivery = BuildDelivery(model, innings.InningsId, striker, bowlerId, computation, rules, oversPerInnings);

        if (new[] { delivery.FielderId, delivery.SecondFielderId }.OfType<int>().Any(fielderId => !bowlingLineup.Contains(fielderId)))
            throw new AppException("fielders must be playing for the bowling side");

        ApplyBatterRetirementLimits(delivery, computation, rules, model);

        // The innings with this delivery added, before the scorer chooses who faces next.
        LiveScoringEngine.Computation ComputeNext() => context.Compute(innings, [.. deliveries, delivery], chosenStrikerId: null);

        if (delivery.DismissedBatsmanId.HasValue)
            CheckIncomingBatter(delivery, computation, ComputeNext);

        if (model.NextStrikerId.HasValue)
        {
            var next = ComputeNext().State;
            if (!next.IsComplete && model.NextStrikerId != next.Striker?.PlayerId && model.NextStrikerId != next.NonStriker?.PlayerId)
                throw new AppException("the batter facing the next ball must be at the crease");
        }

        delivery.OverNumber = computation.LegalBalls / rules.BallsPerOver + 1;
        delivery.BallNumber = computation.State.RequiresBowlerSelection ? 1 : computation.State.LegalBallsInCurrentOver + 1;
        delivery.RequestId = model.RequestId;

        return delivery;
    }

    public static void EnsureInLineup(int playerId, IEnumerable<int> lineup, string label)
    {
        if (!lineup.Contains(playerId))
            throw new AppException("selected {0} is not part of the active lineup", label);
    }

    private static void CheckIncomingBatter(
        BallDelivery delivery,
        LiveScoringEngine.Computation computation,
        Func<LiveScoringEngine.Computation> computeNext)
    {
        if (computation.RemainingBatters.Count == 0)
            delivery.IncomingBatterId = null;

        if (delivery.IncomingBatterId.HasValue)
            EnsureInLineup(delivery.IncomingBatterId.Value, computation.RemainingBatters, "incoming batter");

        // Nobody comes in when the innings ends with this ball.
        if (computeNext().State.IsComplete)
            delivery.IncomingBatterId = null;
        else if (!delivery.IncomingBatterId.HasValue && computation.HasBattersYetToBat)
            throw new AppException(Dismissals.IsRetirement(delivery.DismissalType)
                ? "select the next batter when a batter retires"
                : "select the next batter after a wicket");
    }

    private static BallDelivery BuildDelivery(
        RecordDeliveryRequest model,
        int inningsId,
        int strikerId,
        int bowlerId,
        LiveScoringEngine.Computation computation,
        MatchRulesSettings rules,
        int oversPerInnings)
    {
        var eventType = (model.EventType ?? string.Empty).Trim();
        var legalBallsBeforeDelivery = computation.LegalBalls;
        var shouldRebowlWide = ShouldRebowlExtra("wide", rules, legalBallsBeforeDelivery, oversPerInnings);
        var shouldRebowlNoBall = ShouldRebowlExtra("noball", rules, legalBallsBeforeDelivery, oversPerInnings);

        var noBallAdditionalType = ResolveNoBallAdditionalType(model.NoBallAdditionalType);
        var isWicketEvent = eventType.Equals("wicket", StringComparison.OrdinalIgnoreCase);

        var delivery = eventType.ToLowerInvariant() switch
        {
            // A wicket is a ball like any other, usually with no runs.
            "runs" or "wicket" => new BallDelivery
            {
                InningsId = inningsId,
                BatsmanId = strikerId,
                BowlerId = bowlerId,
                RunsScored = ValidateScoringRuns(isWicketEvent ? model.Runs ?? 0 : model.Runs),
                Extras = null,
                ExtraRuns = 0,
                IsLegalDelivery = true
            },
            "wide" => new BallDelivery
            {
                InningsId = inningsId,
                BatsmanId = strikerId,
                BowlerId = bowlerId,
                RunsScored = 0,
                Extras = "Wide",
                ExtraRuns = rules.WideRunsValue + ValidateAdditionalExtraRuns(model.Runs),
                IsLegalDelivery = !shouldRebowlWide
            },
            "noball" => new BallDelivery
            {
                InningsId = inningsId,
                BatsmanId = strikerId,
                BowlerId = bowlerId,
                RunsScored = noBallAdditionalType == "Runs" ? ValidateAdditionalExtraRuns(model.Runs) : 0,
                Extras = "NoBall",
                ExtraRuns = noBallAdditionalType == "Byes"
                    ? rules.NoBallRunsValue + ValidateAdditionalExtraRuns(model.Runs)
                    : rules.NoBallRunsValue,
                IsLegalDelivery = !shouldRebowlNoBall
            },
            "bye" => new BallDelivery
            {
                InningsId = inningsId,
                BatsmanId = strikerId,
                BowlerId = bowlerId,
                RunsScored = 0,
                Extras = "Bye",
                ExtraRuns = ValidateExtraRuns(model.Runs, 1),
                IsLegalDelivery = true
            },
            "legbye" => new BallDelivery
            {
                InningsId = inningsId,
                BatsmanId = strikerId,
                BowlerId = bowlerId,
                RunsScored = 0,
                Extras = "LegBye",
                ExtraRuns = ValidateExtraRuns(model.Runs, 1),
                IsLegalDelivery = true
            },
            _ => throw new AppException("unsupported scoring event type")
        };

        if (isWicketEvent || !string.IsNullOrWhiteSpace(model.DismissalType))
            AddDismissal(delivery, model, computation);
        else if (model.DismissedBatterId.HasValue)
            throw new AppException("select how the batter was out");

        return delivery;
    }

    private static void AddDismissal(BallDelivery delivery, RecordDeliveryRequest model, LiveScoringEngine.Computation computation)
    {
        var kind = string.IsNullOrWhiteSpace(model.DismissalType)
            ? "Bowled"
            : Dismissals.Find(model.DismissalType) ?? throw new AppException("unknown dismissal type");

        if (!Dismissals.IsPossibleOff(delivery.Extras, kind))
            throw new AppException("a batter cannot be out {0} off this type of delivery", kind.ToLowerInvariant());

        if (model.Runs > 0 && !Dismissals.AllowsRuns(kind))
            throw new AppException("runs cannot be recorded when a batter is out {0}", kind.ToLowerInvariant());

        var batterOutId = model.DismissedBatterId ?? delivery.BatsmanId;
        if (batterOutId != delivery.BatsmanId)
        {
            if (batterOutId != computation.State.NonStriker?.PlayerId)
                throw new AppException("the batter who is out must be at the crease");

            if (!Dismissals.CanBeNonStriker(kind))
                throw new AppException("the non-striker cannot be out {0}", kind.ToLowerInvariant());
        }

        // Retiring hurt happens between balls, so it uses up neither a ball nor a wicket.
        if (Dismissals.IsRetiredNotOut(kind))
            delivery.IsLegalDelivery = false;

        delivery.DismissalType = kind;
        delivery.DismissedBatsmanId = batterOutId;
        delivery.IncomingBatterId = model.NextBatterId;
        delivery.FielderId = model.FielderId;
        delivery.SecondFielderId = model.SecondFielderId;
    }

    private static int ResolveBowlerId(
        RecordDeliveryRequest model,
        LiveScoringEngine.Computation computation,
        HashSet<int> bowlingLineup,
        MatchRulesSettings rules)
    {
        if (computation.State.RequiresBowlerSelection)
        {
            if (!model.BowlerId.HasValue)
                throw new AppException("select the current bowler before recording the next delivery");

            if (!bowlingLineup.Contains(model.BowlerId.Value))
                throw new AppException("selected bowler is not part of the bowling XI");

            if (model.BowlerId == computation.State.PreviousBowlerId)
                throw new AppException("select a different bowler to start the next over");

            if (rules.BowlerOverLimit.HasValue
                && HasBowlerReachedLimit(model.BowlerId.Value, computation.State.BowlingScorecard, rules.BallsPerOver, rules.BowlerOverLimit.Value))
            {
                throw new AppException("selected bowler has reached the over limit");
            }

            return model.BowlerId.Value;
        }

        if (model.BowlerId.HasValue && model.BowlerId != computation.CurrentBowlerId)
            throw new AppException("the current over is already in progress with a different bowler");

        return computation.CurrentBowlerId
            ?? throw new AppException("select the current bowler before recording the next delivery");
    }

    private static int ValidateScoringRuns(int? runs)
    {
        if (runs is not (>= 0 and <= 6))
            throw new AppException("runs must be between 0 and 6");

        return runs.Value;
    }

    private static int ValidateExtraRuns(int? runs, int minimumValue)
    {
        var resolvedRuns = runs ?? minimumValue;
        if (resolvedRuns < minimumValue)
            throw new AppException("extra runs must be at least {0}", minimumValue);

        if (resolvedRuns > MaxExtraRuns)
            throw new AppException("extra runs cannot be more than {0}", MaxExtraRuns);

        return resolvedRuns;
    }

    private static int ValidateAdditionalExtraRuns(int? runs)
    {
        var additionalRuns = runs ?? 0;
        if (additionalRuns < 0)
            throw new AppException("additional runs cannot be negative");

        if (additionalRuns > MaxExtraRuns)
            throw new AppException("additional runs cannot be more than {0}", MaxExtraRuns);

        return additionalRuns;
    }

    private static string ResolveNoBallAdditionalType(string? noBallAdditionalType)
    {
        if (string.IsNullOrWhiteSpace(noBallAdditionalType))
            return "Runs";

        if (noBallAdditionalType.Equals("Runs", StringComparison.OrdinalIgnoreCase))
            return "Runs";

        if (noBallAdditionalType.Equals("Byes", StringComparison.OrdinalIgnoreCase))
            return "Byes";

        throw new AppException("no-ball additional runs type must be Runs or Byes");
    }

    private static bool ShouldRebowlExtra(string eventType, MatchRulesSettings rules, int legalBallsBeforeDelivery, int oversPerInnings)
    {
        var isLastOver = legalBallsBeforeDelivery / rules.BallsPerOver + 1 >= oversPerInnings;

        if (eventType.Equals("wide", StringComparison.OrdinalIgnoreCase))
        {
            if (rules.RebowlWides)
                return true;

            return rules.RebowlWidesInLastOverOnly && isLastOver;
        }

        if (eventType.Equals("noball", StringComparison.OrdinalIgnoreCase))
        {
            if (rules.RebowlNoBalls)
                return true;

            return rules.RebowlNoBallsInLastOverOnly && isLastOver;
        }

        return false;
    }

    private static bool HasBowlerReachedLimit(int bowlerId, IEnumerable<LiveBowlerState> bowlingScorecard, int ballsPerOver, int overLimit)
    {
        var bowler = bowlingScorecard.FirstOrDefault(entry => entry.PlayerId == bowlerId);
        if (bowler == null)
            return false;

        var legalBalls = ParseOversToBalls(bowler.Overs, ballsPerOver);
        return legalBalls >= overLimit * ballsPerOver;
    }

    private static int ParseOversToBalls(string overs, int ballsPerOver)
    {
        var parts = overs.Split('.');
        if (parts.Length != 2)
            return 0;

        if (!int.TryParse(parts[0], out var completedOvers) || !int.TryParse(parts[1], out var ballsInCurrentOver))
            return 0;

        return completedOvers * ballsPerOver + ballsInCurrentOver;
    }

    private static void ApplyBatterRetirementLimits(
        BallDelivery delivery,
        LiveScoringEngine.Computation computation,
        MatchRulesSettings rules,
        RecordDeliveryRequest model)
    {
        // Only one batter can leave on a ball, so a striker who also reached a limit retires after their next one.
        if (delivery.DismissedBatsmanId.HasValue)
            return;

        var striker = computation.State.Striker;
        if (striker == null)
            return;

        var projectedRuns = striker.Runs + delivery.RunsScored;
        var projectedBalls = striker.Balls + (LiveScoringEngine.CountsAsBallFaced(delivery) ? 1 : 0);

        var reachedBallsLimit = rules.MaxBallsPerBatter.HasValue && projectedBalls >= rules.MaxBallsPerBatter.Value;
        var reachedRunsLimit = rules.MaxRunsPerBatter.HasValue && projectedRuns >= rules.MaxRunsPerBatter.Value;

        if (!(reachedBallsLimit || reachedRunsLimit))
            return;

        if (rules.LastManStanding && computation.RemainingBatters.Count == 0)
            return;

        if (computation.RemainingBatters.Count > 0
            && model.NextBatterId.HasValue
            && !computation.RemainingBatters.Contains(model.NextBatterId.Value))
        {
            throw new AppException("selected next batter is not available");
        }

        delivery.DismissalType = "Retired out";
        delivery.DismissedBatsmanId = striker.PlayerId;
        delivery.IncomingBatterId = model.NextBatterId;
        delivery.OtherDetails = reachedBallsLimit && reachedRunsLimit
            ? "Retired out (max balls and max runs reached)"
            : reachedBallsLimit
                ? "Retired out (max balls reached)"
                : "Retired out (max runs reached)";
    }
}
