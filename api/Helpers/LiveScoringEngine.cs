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
        public bool IsRetiredHurt => !IsOut && Dismissal != null;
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
        /// <summary>Batters who can come in next: those yet to bat, then those who retired hurt.</summary>
        public required List<int> RemainingBatters { get; init; }
        public required bool HasBattersYetToBat { get; init; }
        public required int BallsPerOver { get; init; }
        /// <summary>Who was at the other end for each delivery, in the same order.</summary>
        public required List<int?> NonStrikers { get; init; }
        public int? CurrentBowlerId => State.CurrentBowler?.PlayerId;
        public int LegalBalls => ParseBalls(State.Overs, BallsPerOver);
    }

    /// <summary>A retirement recorded between balls is an event in the innings, but not a delivery.</summary>
    public static bool IsBall(BallDelivery delivery)
    {
        return delivery.IsLegalDelivery || !string.IsNullOrWhiteSpace(delivery.Extras);
    }

    /// <summary>A batter faces every ball except a wide, whether or not it has to be bowled again.</summary>
    public static bool CountsAsBallFaced(BallDelivery delivery)
    {
        return IsBall(delivery) && !string.Equals(delivery.Extras, ExtraType.Wide, StringComparison.OrdinalIgnoreCase);
    }

    /// <param name="chosenStrikerId">
    /// Who the scorer has put on strike since the last delivery. Earlier changes need no record of
    /// their own, because each delivery says who faced it.
    /// </param>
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
        int? targetRuns,
        int? chosenStrikerId)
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
        var nonStrikers = new List<int?>();

        int? strikerId = innings.OpeningStrikerPlayerId ?? battingOrder.Cast<int?>().FirstOrDefault();
        int? nonStrikerId = innings.OpeningNonStrikerPlayerId ?? battingOrder.Skip(1).Cast<int?>().FirstOrDefault();

        // Everyone who has come in, in the order they did.
        var batted = new List<int>();
        SendIn(strikerId);
        SendIn(nonStrikerId);

        var totalRuns = 0;
        var wickets = 0;
        var extras = 0;
        var legalBalls = 0;
        var lastBowlerId = 0;
        var isOverInProgress = false;
        var partnershipRuns = 0;
        var partnershipBalls = 0;
        var bowlerRunsInOver = 0;

        foreach (var delivery in deliveries)
        {
            PutOnStrike(delivery.BatsmanId);
            nonStrikers.Add(nonStrikerId);

            if (!IsBall(delivery))
            {
                RetireBetweenBalls(delivery);
                recentDeliveries.Add(ToDeliveryLabel(delivery, noBallRunsValue));
                TrimRecentDeliveries();
                continue;
            }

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

            battingAccumulators[delivery.BatsmanId].Runs += delivery.RunsScored;

            if (delivery.RunsScored == 4)
                battingAccumulators[delivery.BatsmanId].Fours++;
            else if (delivery.RunsScored == 6)
                battingAccumulators[delivery.BatsmanId].Sixes++;

            if (delivery.IsLegalDelivery)
            {
                legalBalls++;
                bowler.LegalBalls++;
            }

            if (CountsAsBallFaced(delivery))
            {
                partnershipBalls++;
                battingAccumulators[delivery.BatsmanId].Balls++;
            }

            // Byes and leg byes are not charged to the bowler, so they do not spoil a maiden.
            var bowlerRuns = delivery.RunsScored;
            if (string.Equals(delivery.Extras, ExtraType.Wide, StringComparison.OrdinalIgnoreCase))
                bowlerRuns += delivery.ExtraRuns;
            else if (string.Equals(delivery.Extras, ExtraType.NoBall, StringComparison.OrdinalIgnoreCase))
                bowlerRuns += Math.Min(delivery.ExtraRuns, noBallRunsValue);

            bowler.RunsConceded += bowlerRuns;
            bowlerRunsInOver += bowlerRuns;

            if (delivery.DismissedBatsmanId.HasValue && Dismissals.IsRetiredNotOut(delivery.DismissalType))
            {
                battingAccumulators[delivery.DismissedBatsmanId.Value].Dismissal = BuildLiveDismissal(delivery, playersById);
            }
            else if (delivery.DismissedBatsmanId.HasValue)
            {
                wickets++;

                // Deliveries stored without a dismissal type have always been credited to the bowler.
                if (string.IsNullOrWhiteSpace(delivery.DismissalType) || Dismissals.CreditsBowler(delivery.DismissalType))
                    bowler.Wickets++;

                var dismissedBatter = battingAccumulators[delivery.DismissedBatsmanId.Value];
                dismissedBatter.IsOut = true;
                dismissedBatter.Dismissal = BuildLiveDismissal(delivery, playersById);

                var dismissedPlayerLabel = dismissedBatter.PlayerName;
                if (Dismissals.IsRetirement(delivery.DismissalType))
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

            ReplaceDepartingBatter(delivery);

            var runsThatRotateEnds = totalDeliveryRuns;
            if (string.Equals(delivery.Extras, ExtraType.Wide, StringComparison.OrdinalIgnoreCase))
            {
                // Only completed runs on a wide rotate strike; the base wide penalty does not.
                runsThatRotateEnds = Math.Max(0, delivery.ExtraRuns - wideRunsValue);
            }
            else if (string.Equals(delivery.Extras, ExtraType.NoBall, StringComparison.OrdinalIgnoreCase))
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
                if (bowlerRunsInOver == 0)
                    bowler.Maidens++;

                bowlerRunsInOver = 0;
                isOverInProgress = false;
                if (strikerId.HasValue && nonStrikerId.HasValue)
                    (strikerId, nonStrikerId) = (nonStrikerId, strikerId);
            }

            recentDeliveries.Add(ToDeliveryLabel(delivery, noBallRunsValue));
            if (delivery.IsLegalDelivery && legalBalls % ballsPerOver == 0)
            {
                recentDeliveries.Add("|");
            }

            TrimRecentDeliveries();
        }

        PutOnStrike(chosenStrikerId);

        var wicketLimit = lastManStanding
            ? playersPerSide
            : Math.Max(1, playersPerSide - 1);

        var remainingBatters = battingOrder
            .Where(playerId => playerId != strikerId
                && playerId != nonStrikerId
                && !battingAccumulators[playerId].IsOut)
            .OrderBy(playerId => battingAccumulators[playerId].IsRetiredHurt)
            .ToList();
        var hasBattersYetToBat = remainingBatters.Any(playerId => !battingAccumulators[playerId].IsRetiredHurt);

        // Batters who retired hurt may be unable to return, which leaves nobody to fill the crease.
        var creaseIsShort = !strikerId.HasValue || (!lastManStanding && !nonStrikerId.HasValue);
        var noBatterAvailable = deliveries.Count > 0 && creaseIsShort && !hasBattersYetToBat;

        var inningsComplete = wickets >= wicketLimit
            || noBatterAvailable
            || legalBalls >= oversPerInnings * ballsPerOver
            || (targetRuns.HasValue && totalRuns >= targetRuns.Value);

        // A wide or no-ball starts the over, so the bowler is fixed from the first delivery.
        var requiresBowlerSelection = !inningsComplete && !isOverInProgress;

        var currentBowler = requiresBowlerSelection || lastBowlerId == 0
            ? null
            : CreateBowlerState(bowlerAccumulators[lastBowlerId], true, ballsPerOver);

        var battingScorecard = batted
            .Union(battingOrder)
            .Select(playerId => CreateBatterState(
                battingAccumulators[playerId],
                strikerId == playerId,
                batted.Contains(playerId)))
            .ToList();

        var bowlingScorecard = bowlerAccumulators.Values
            .OrderByDescending(bowler => bowler.PlayerId == lastBowlerId && !requiresBowlerSelection)
            .ThenBy(bowler => bowler.PlayerName)
            .Select(bowler => CreateBowlerState(
                bowler,
                bowler.PlayerId == lastBowlerId && !requiresBowlerSelection,
                ballsPerOver))
            .ToList();

        var state = new LiveInningsState
        {
            InningsId = innings.InningsId,
            InningsNumber = innings.InningsNumber,
            BattingTeamName = battingTeamName,
            BowlingTeamName = bowlingTeamName,
            Runs = totalRuns,
            Wickets = wickets,
            WicketsInHand = wicketLimit - wickets,
            Overs = FormatOvers(legalBalls, ballsPerOver),
            Extras = extras,
            IsComplete = inningsComplete,
            CurrentRunRate = legalBalls == 0 ? 0 : Math.Round(totalRuns / (legalBalls / (double)ballsPerOver), 2),
            RequiredRunRate = CalculateRequiredRunRate(targetRuns, totalRuns, legalBalls, oversPerInnings, ballsPerOver),
            RequiresBowlerSelection = requiresBowlerSelection,
            LegalBallsInCurrentOver = legalBalls % ballsPerOver,
            Striker = strikerId.HasValue && battingAccumulators.TryGetValue(strikerId.Value, out var striker)
                ? CreateBatterState(striker, true, true)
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
            HasBattersYetToBat = hasBattersYetToBat,
            BallsPerOver = ballsPerOver,
            NonStrikers = nonStrikers
        };

        // A batter who returns after retiring hurt keeps their place.
        void SendIn(int? playerId)
        {
            if (playerId.HasValue && battingAccumulators.ContainsKey(playerId.Value) && !batted.Contains(playerId.Value))
                batted.Add(playerId.Value);
        }

        void PutOnStrike(int? playerId)
        {
            if (playerId.HasValue && playerId == nonStrikerId)
                (strikerId, nonStrikerId) = (nonStrikerId, strikerId);
        }

        void RetireBetweenBalls(BallDelivery retirement)
        {
            if (!retirement.DismissedBatsmanId.HasValue)
                return;

            battingAccumulators[retirement.DismissedBatsmanId.Value].Dismissal = BuildLiveDismissal(retirement, playersById);
            ReplaceDepartingBatter(retirement);
        }

        void ReplaceDepartingBatter(BallDelivery delivery)
        {
            if (!delivery.DismissedBatsmanId.HasValue)
                return;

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
            }
            else if (delivery.DismissedBatsmanId == nonStrikerId)
            {
                nonStrikerId = delivery.IncomingBatterId;
            }
            else
            {
                return;
            }

            partnershipRuns = 0;
            partnershipBalls = 0;
            SendIn(delivery.IncomingBatterId);

            // A batter who retired hurt is batting again.
            if (delivery.IncomingBatterId.HasValue
                && battingAccumulators.TryGetValue(delivery.IncomingBatterId.Value, out var incoming)
                && incoming.IsRetiredHurt)
            {
                incoming.Dismissal = null;
            }
        }

        void TrimRecentDeliveries()
        {
            while (recentDeliveries.Count > 10)
                recentDeliveries.RemoveAt(0);
        }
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

    private static LiveBatterState CreateBatterState(BatterAccumulator batter, bool isStriker, bool hasBatted)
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
            HasBatted = hasBatted,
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

    private static string ToDeliveryLabel(BallDelivery delivery, int noBallRunsValue)
    {
        if (Dismissals.IsRetirement(delivery.DismissalType))
            return "RET";

        var label = ToRunsLabel(delivery, noBallRunsValue);
        if (!delivery.DismissedBatsmanId.HasValue)
            return label;

        return label == "•" ? "W" : $"{label}+W";
    }

    private static string ToRunsLabel(BallDelivery delivery, int noBallRunsValue)
    {
        return delivery.Extras switch
        {
            ExtraType.Wide => delivery.ExtraRuns > 1 ? $"WD{delivery.ExtraRuns}" : "WD",
            ExtraType.NoBall when delivery.RunsScored > 0 => $"NB+{delivery.RunsScored}",
            ExtraType.NoBall when delivery.ExtraRuns > noBallRunsValue => $"NB+B{delivery.ExtraRuns - noBallRunsValue}",
            ExtraType.NoBall => "NB",
            ExtraType.Bye => delivery.ExtraRuns > 1 ? $"B{delivery.ExtraRuns}" : "B",
            ExtraType.LegBye => delivery.ExtraRuns > 1 ? $"LB{delivery.ExtraRuns}" : "LB",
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

        return Dismissals.Find(kind) switch
        {
            Dismissals.Bowled when !string.IsNullOrWhiteSpace(bowlerName)
                => $"b {bowlerName}",
            Dismissals.Lbw when !string.IsNullOrWhiteSpace(bowlerName)
                => $"lbw b {bowlerName}",
            Dismissals.Caught when !string.IsNullOrWhiteSpace(fielderName) && !string.IsNullOrWhiteSpace(bowlerName)
                => $"c {fielderName} b {bowlerName}",
            Dismissals.CaughtAndBowled when !string.IsNullOrWhiteSpace(bowlerName)
                => $"c & b {bowlerName}",
            Dismissals.Stumped when !string.IsNullOrWhiteSpace(fielderName) && !string.IsNullOrWhiteSpace(bowlerName)
                => $"st {fielderName} b {bowlerName}",
            Dismissals.RunOut when !string.IsNullOrWhiteSpace(fielderName) && !string.IsNullOrWhiteSpace(secondFielderName)
                => $"run out ({fielderName}/{secondFielderName})",
            Dismissals.RunOut when !string.IsNullOrWhiteSpace(fielderName)
                => $"run out ({fielderName})",
            Dismissals.RunOut => "run out",
            _ => kind
        };
    }
}
