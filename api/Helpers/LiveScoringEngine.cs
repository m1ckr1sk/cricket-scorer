using System.Text.Json;
using WebApi.Entities;
using WebApi.Models.Matches;

namespace WebApi.Helpers;

internal static class LiveScoringEngine
{
    private sealed class BatterAccumulator
    {
        public required int PlayerId { get; init; }
        public required string PlayerName { get; init; }
        public int Runs { get; set; }
        public int Balls { get; set; }
        public int Fours { get; set; }
        public int Sixes { get; set; }
        public bool IsOut { get; set; }
        public string? Dismissal { get; set; }
    }

    private sealed class BowlerAccumulator
    {
        public required int PlayerId { get; init; }
        public required string PlayerName { get; init; }
        public int LegalBalls { get; set; }
        public int Maidens { get; set; }
        public int RunsConceded { get; set; }
        public int Wickets { get; set; }
    }

    internal sealed class Computation
    {
        public required MatchInnings UpdatedInnings { get; init; }
        public required LiveInningsState State { get; init; }
        public required List<int> RemainingBatters { get; init; }
        public required int BallsPerOver { get; init; }
        public int? CurrentBowlerId => State.CurrentBowler?.PlayerId;
        public int LegalBalls => ParseBalls(State.Overs, BallsPerOver);
    }

    public static Computation Compute(
        MatchInnings innings,
        IReadOnlyList<BallDelivery> deliveries,
        IReadOnlyList<MatchTeamSelection> battingSelections,
        IReadOnlyDictionary<int, Player> playersById,
        string battingTeamName,
        string bowlingTeamName,
        int oversPerInnings,
        int ballsPerOver,
        int wideRunsValue,
        int noBallRunsValue,
        int playersPerSide,
        bool lastManStanding,
        int? targetRuns)
    {
        var battingOrder = ReadBattingOrder(innings, battingSelections);
        var battingAccumulators = battingOrder.ToDictionary(
            playerId => playerId,
            playerId => new BatterAccumulator
            {
                PlayerId = playerId,
                PlayerName = playersById[playerId].Name ?? $"Player {playerId}"
            });

        var bowlerAccumulators = new Dictionary<int, BowlerAccumulator>();
        var fallOfWickets = new List<LiveFallOfWicket>();
        var recentDeliveries = new List<string>();

        int? strikerId = innings.OpeningStrikerPlayerId ?? battingOrder.Cast<int?>().FirstOrDefault();
        int? nonStrikerId = innings.OpeningNonStrikerPlayerId ?? battingOrder.Skip(1).Cast<int?>().FirstOrDefault();

        var totalRuns = 0;
        var wickets = 0;
        var extras = 0;
        var legalBalls = 0;
        var lastBowlerId = 0;
        var isOverInProgress = false;
        var partnershipRuns = 0;
        var partnershipBalls = 0;
        var currentOverRuns = 0;

        foreach (var delivery in deliveries)
        {
            lastBowlerId = delivery.BowlerId;
            isOverInProgress = true;

            if (!bowlerAccumulators.TryGetValue(delivery.BowlerId, out var bowler))
            {
                bowler = new BowlerAccumulator
                {
                    PlayerId = delivery.BowlerId,
                    PlayerName = playersById[delivery.BowlerId].Name ?? $"Player {delivery.BowlerId}"
                };
                bowlerAccumulators.Add(delivery.BowlerId, bowler);
            }

            var totalDeliveryRuns = delivery.RunsScored + delivery.ExtraRuns;
            totalRuns += totalDeliveryRuns;
            extras += delivery.ExtraRuns;
            partnershipRuns += totalDeliveryRuns;
            currentOverRuns += totalDeliveryRuns;

            battingAccumulators[delivery.BatsmanId].Runs += delivery.RunsScored;

            if (delivery.RunsScored == 4)
                battingAccumulators[delivery.BatsmanId].Fours++;
            else if (delivery.RunsScored == 6)
                battingAccumulators[delivery.BatsmanId].Sixes++;

            if (delivery.IsLegalDelivery)
            {
                legalBalls++;
                partnershipBalls++;
                battingAccumulators[delivery.BatsmanId].Balls++;
                bowler.LegalBalls++;
            }

            if (string.Equals(delivery.Extras, "Wide", StringComparison.OrdinalIgnoreCase)
                || string.Equals(delivery.Extras, "NoBall", StringComparison.OrdinalIgnoreCase))
            {
                bowler.RunsConceded += delivery.ExtraRuns;
            }

            bowler.RunsConceded += delivery.RunsScored;

            if (delivery.DismissedBatsmanId.HasValue)
            {
                wickets++;

                var isRunOut = string.Equals(delivery.DismissalType, "Run out", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(delivery.DismissalType, "Retired hurt", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(delivery.DismissalType, "Retired out", StringComparison.OrdinalIgnoreCase);

                if (!isRunOut)
                    bowler.Wickets++;

                var dismissedBatter = battingAccumulators[delivery.DismissedBatsmanId.Value];
                dismissedBatter.IsOut = true;
                dismissedBatter.Dismissal = BuildLiveDismissal(delivery, playersById);

                var dismissedPlayerLabel = dismissedBatter.PlayerName;
                if (string.Equals(delivery.DismissalType, "Retired out", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(delivery.DismissalType, "Retired hurt", StringComparison.OrdinalIgnoreCase))
                {
                    dismissedPlayerLabel = $"{dismissedPlayerLabel} (Retired)";
                }

                fallOfWickets.Add(new LiveFallOfWicket
                {
                    WicketNumber = wickets,
                    Score = totalRuns,
                    PlayerName = dismissedPlayerLabel,
                    Over = FormatOvers(legalBalls, ballsPerOver)
                });
            }

            if (delivery.DismissedBatsmanId == strikerId)
            {
                if (delivery.IncomingBatterId.HasValue)
                {
                    strikerId = delivery.IncomingBatterId;
                }
                else if (lastManStanding && nonStrikerId.HasValue)
                {
                    strikerId = nonStrikerId;
                    nonStrikerId = null;
                }
                else
                {
                    strikerId = null;
                }
                partnershipRuns = 0;
                partnershipBalls = 0;
            }
            else if (delivery.DismissedBatsmanId == nonStrikerId)
            {
                nonStrikerId = delivery.IncomingBatterId;
                partnershipRuns = 0;
                partnershipBalls = 0;
            }

            var runsThatRotateEnds = totalDeliveryRuns;
            if (string.Equals(delivery.Extras, "Wide", StringComparison.OrdinalIgnoreCase))
            {
                // Only completed runs on a wide rotate strike; the base wide penalty does not.
                runsThatRotateEnds = Math.Max(0, delivery.ExtraRuns - wideRunsValue);
            }
            else if (string.Equals(delivery.Extras, "NoBall", StringComparison.OrdinalIgnoreCase))
            {
                // For no-balls, only additional runs (bat or byes) rotate strike.
                runsThatRotateEnds = delivery.RunsScored + Math.Max(0, delivery.ExtraRuns - noBallRunsValue);
            }

            if (runsThatRotateEnds % 2 == 1 && strikerId.HasValue && nonStrikerId.HasValue)
            {
                (strikerId, nonStrikerId) = (nonStrikerId, strikerId);
            }

            if (delivery.IsLegalDelivery && legalBalls % ballsPerOver == 0)
            {
                if (currentOverRuns == 0)
                    bowler.Maidens++;

                currentOverRuns = 0;
                isOverInProgress = false;
                if (strikerId.HasValue && nonStrikerId.HasValue)
                    (strikerId, nonStrikerId) = (nonStrikerId, strikerId);
            }

            recentDeliveries.Add(ToDeliveryLabel(delivery));
            if (delivery.IsLegalDelivery && legalBalls % ballsPerOver == 0)
            {
                recentDeliveries.Add("|");
            }

            while (recentDeliveries.Count > 10)
            {
                recentDeliveries.RemoveAt(0);
            }
        }

        var wicketLimit = lastManStanding
            ? playersPerSide
            : Math.Max(1, playersPerSide - 1);

        var inningsComplete = wickets >= wicketLimit
            || legalBalls >= oversPerInnings * ballsPerOver
            || (targetRuns.HasValue && totalRuns >= targetRuns.Value);

        // A wide or no-ball starts the over, so the bowler is fixed from the first delivery.
        var requiresBowlerSelection = !inningsComplete && !isOverInProgress;

        var currentBowler = requiresBowlerSelection || lastBowlerId == 0
            ? null
            : CreateBowlerState(bowlerAccumulators[lastBowlerId], true, ballsPerOver);

        var battingScorecard = battingOrder
            .Select(playerId => CreateBatterState(
                battingAccumulators[playerId],
                strikerId == playerId,
                nonStrikerId == playerId))
            .ToList();

        var bowlingScorecard = bowlerAccumulators.Values
            .OrderByDescending(bowler => bowler.PlayerId == lastBowlerId && !requiresBowlerSelection)
            .ThenBy(bowler => bowler.PlayerName)
            .Select(bowler => CreateBowlerState(
                bowler,
                bowler.PlayerId == lastBowlerId && !requiresBowlerSelection,
                ballsPerOver))
            .ToList();

        var remainingBatters = battingOrder
            .Where(playerId => playerId != strikerId
                && playerId != nonStrikerId
                && !battingAccumulators[playerId].IsOut
                && battingAccumulators[playerId].Runs == 0
                && battingAccumulators[playerId].Balls == 0)
            .ToList();

        var state = new LiveInningsState
        {
            InningsId = innings.InningsId,
            InningsNumber = innings.InningsNumber,
            BattingTeamName = battingTeamName,
            BowlingTeamName = bowlingTeamName,
            Runs = totalRuns,
            Wickets = wickets,
            Overs = FormatOvers(legalBalls, ballsPerOver),
            Extras = extras,
            IsComplete = inningsComplete,
            CurrentRunRate = legalBalls == 0 ? 0 : Math.Round(totalRuns / (legalBalls / (double)ballsPerOver), 2),
            RequiredRunRate = CalculateRequiredRunRate(targetRuns, totalRuns, legalBalls, oversPerInnings, ballsPerOver),
            RequiresBowlerSelection = requiresBowlerSelection,
            LegalBallsInCurrentOver = legalBalls % ballsPerOver,
            Striker = strikerId.HasValue && battingAccumulators.TryGetValue(strikerId.Value, out var striker)
                ? CreateBatterState(striker, true, false)
                : null,
            NonStriker = nonStrikerId.HasValue && battingAccumulators.TryGetValue(nonStrikerId.Value, out var nonStriker)
                ? CreateBatterState(nonStriker, false, true)
                : null,
            CurrentBowler = currentBowler,
            PreviousBowlerId = requiresBowlerSelection && lastBowlerId != 0 ? lastBowlerId : null,
            CurrentPartnership = strikerId.HasValue && nonStrikerId.HasValue && !inningsComplete
                ? new LivePartnership
                {
                    Batters = $"{playersById[strikerId.Value].Name} / {playersById[nonStrikerId.Value].Name}",
                    Runs = partnershipRuns,
                    Balls = partnershipBalls
                }
                : null,
            BattingScorecard = battingScorecard,
            BowlingScorecard = bowlingScorecard,
            FallOfWickets = fallOfWickets,
            RecentDeliveries = recentDeliveries
        };

        return new Computation
        {
            UpdatedInnings = new MatchInnings
            {
                InningsId = innings.InningsId,
                MatchId = innings.MatchId,
                InningsNumber = innings.InningsNumber,
                BattingTeamId = innings.BattingTeamId,
                BowlingTeamId = innings.BowlingTeamId,
                Runs = totalRuns,
                Wickets = wickets,
                Overs = decimal.Parse(FormatOvers(legalBalls, ballsPerOver)),
                Extras = extras,
                OpeningStrikerPlayerId = innings.OpeningStrikerPlayerId,
                OpeningNonStrikerPlayerId = innings.OpeningNonStrikerPlayerId,
                StrikerPlayerId = strikerId,
                NonStrikerPlayerId = nonStrikerId,
                BattingOrderJson = innings.BattingOrderJson,
                IsComplete = inningsComplete
            },
            State = state,
            RemainingBatters = remainingBatters,
            BallsPerOver = ballsPerOver
        };
    }

    private static string FormatOvers(int legalBalls, int ballsPerOver)
    {
        return $"{legalBalls / ballsPerOver}.{legalBalls % ballsPerOver}";
    }

    private static int ParseBalls(string overs, int ballsPerOver)
    {
        var parts = overs.Split('.');
        if (parts.Length != 2)
        {
            return 0;
        }

        return int.Parse(parts[0]) * ballsPerOver + int.Parse(parts[1]);
    }

    private static double? CalculateRequiredRunRate(int? targetRuns, int currentRuns, int legalBalls, int oversPerInnings, int ballsPerOver)
    {
        if (!targetRuns.HasValue || currentRuns >= targetRuns.Value)
        {
            return null;
        }

        var remainingBalls = oversPerInnings * ballsPerOver - legalBalls;
        if (remainingBalls <= 0)
        {
            return null;
        }

        return Math.Round((targetRuns.Value - currentRuns) / (remainingBalls / (double)ballsPerOver), 2);
    }

    private static LiveBatterState CreateBatterState(BatterAccumulator batter, bool isStriker, bool isNonStriker)
    {
        return new LiveBatterState
        {
            PlayerId = batter.PlayerId,
            PlayerName = batter.PlayerName,
            Runs = batter.Runs,
            Balls = batter.Balls,
            Fours = batter.Fours,
            Sixes = batter.Sixes,
            StrikeRate = batter.Balls == 0 ? 0 : Math.Round(batter.Runs * 100d / batter.Balls, 1),
            IsOnStrike = isStriker,
            IsOut = batter.IsOut,
            Dismissal = batter.Dismissal
        };
    }

    private static LiveBowlerState CreateBowlerState(BowlerAccumulator bowler, bool isCurrent, int ballsPerOver)
    {
        return new LiveBowlerState
        {
            PlayerId = bowler.PlayerId,
            PlayerName = bowler.PlayerName,
            Overs = FormatOvers(bowler.LegalBalls, ballsPerOver),
            Maidens = bowler.Maidens,
            RunsConceded = bowler.RunsConceded,
            Wickets = bowler.Wickets,
            Economy = bowler.LegalBalls == 0 ? 0 : Math.Round(bowler.RunsConceded / (bowler.LegalBalls / (double)ballsPerOver), 2),
            IsCurrent = isCurrent
        };
    }

    private static List<int> ReadBattingOrder(MatchInnings innings, IReadOnlyList<MatchTeamSelection> battingSelections)
    {
        var battingOrder = JsonSerializer.Deserialize<List<int>>(innings.BattingOrderJson ?? "[]") ?? [];
        if (battingOrder.Count > 0)
        {
            return battingOrder;
        }

        return battingSelections
            .Where(selection => selection.IsPlayingXi)
            .Select(selection => selection.PlayerId)
            .ToList();
    }

    private static string ToDeliveryLabel(BallDelivery delivery)
    {
        if (delivery.DismissedBatsmanId.HasValue)
        {
            if (string.Equals(delivery.DismissalType, "Retired out", StringComparison.OrdinalIgnoreCase)
                || string.Equals(delivery.DismissalType, "Retired hurt", StringComparison.OrdinalIgnoreCase))
            {
                return "RET";
            }

            return "W";
        }

        return delivery.Extras switch
        {
            "Wide" => delivery.ExtraRuns > 1 ? $"WD{delivery.ExtraRuns}" : "WD",
            "NoBall" when delivery.RunsScored > 0 => $"NB+{delivery.RunsScored}",
            "NoBall" when delivery.ExtraRuns > 1 => $"NB+B{delivery.ExtraRuns - 1}",
            "NoBall" => "NB",
            "Bye" => delivery.ExtraRuns > 1 ? $"B{delivery.ExtraRuns}" : "B",
            "LegBye" => delivery.ExtraRuns > 1 ? $"LB{delivery.ExtraRuns}" : "LB",
            _ => delivery.RunsScored + delivery.ExtraRuns == 0
                ? "•"
                : (delivery.RunsScored + delivery.ExtraRuns).ToString()
        };
    }

    private static string BuildLiveDismissal(BallDelivery delivery, IReadOnlyDictionary<int, Player> playersById)
    {
        var kind = (delivery.DismissalType ?? "Out").Trim();
        var bowlerName = playersById.TryGetValue(delivery.BowlerId, out var bowler) ? bowler.Name : null;
        var fielderName = delivery.FielderId.HasValue && playersById.TryGetValue(delivery.FielderId.Value, out var fielder)
            ? fielder.Name : null;
        var secondFielderName = delivery.SecondFielderId.HasValue && playersById.TryGetValue(delivery.SecondFielderId.Value, out var secondFielder)
            ? secondFielder.Name : null;

        return kind.ToLowerInvariant() switch
        {
            "bowled" when !string.IsNullOrWhiteSpace(bowlerName)
                => $"b {bowlerName}",
            "lbw" when !string.IsNullOrWhiteSpace(bowlerName)
                => $"lbw b {bowlerName}",
            "caught" when !string.IsNullOrWhiteSpace(fielderName) && !string.IsNullOrWhiteSpace(bowlerName)
                => $"c {fielderName} b {bowlerName}",
            "caught and bowled" when !string.IsNullOrWhiteSpace(bowlerName)
                => $"c & b {bowlerName}",
            "stumped" when !string.IsNullOrWhiteSpace(fielderName) && !string.IsNullOrWhiteSpace(bowlerName)
                => $"st {fielderName} b {bowlerName}",
            "run out" when !string.IsNullOrWhiteSpace(fielderName) && !string.IsNullOrWhiteSpace(secondFielderName)
                => $"run out ({fielderName}/{secondFielderName})",
            "run out" when !string.IsNullOrWhiteSpace(fielderName)
                => $"run out ({fielderName})",
            "run out" => "run out",
            _ => kind
        };
    }
}
