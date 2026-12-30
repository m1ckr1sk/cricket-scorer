namespace WebApi.Helpers;

/// <summary>Scoring rules for how a batter leaves the crease, shared by live scoring and imported matches.</summary>
internal static class Dismissals
{
    public const string Bowled = "Bowled";
    public const string Caught = "Caught";
    public const string CaughtAndBowled = "Caught and bowled";
    public const string Lbw = "LBW";
    public const string RunOut = "Run out";
    public const string Stumped = "Stumped";
    public const string HitWicket = "Hit wicket";
    public const string HitTheBallTwice = "Hit the ball twice";
    public const string ObstructingTheField = "Obstructing the field";
    public const string TimedOut = "Timed out";
    public const string RetiredHurt = "Retired hurt";
    public const string RetiredNotOut = "Retired not out";
    public const string RetiredOut = "Retired out";

    private static readonly string[] KnownKinds =
    [
        Bowled, Caught, CaughtAndBowled, Lbw, RunOut, Stumped, HitWicket, HitTheBallTwice,
        ObstructingTheField, TimedOut, RetiredHurt, RetiredNotOut, RetiredOut
    ];

    /// <summary>The usual spelling of a dismissal, or null if it is not a real one.</summary>
    public static string? Find(string? kind) =>
        KnownKinds.FirstOrDefault(known => known.Equals(kind?.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>The batter left without being out: it is not a wicket, and they may bat again.</summary>
    public static bool IsRetiredNotOut(string? kind) => Find(kind) is RetiredHurt or RetiredNotOut;

    public static bool IsRetirement(string? kind) => IsRetiredNotOut(kind) || Find(kind) == RetiredOut;

    /// <summary>The batters may have completed runs before the wicket fell.</summary>
    public static bool AllowsRuns(string? kind) => Find(kind) is RunOut or ObstructingTheField;

    public static bool CanBeNonStriker(string? kind) => AllowsRuns(kind) || IsRetirement(kind);

    /// <summary>Whether a batter can be out this way off a ball with these extras, or none.</summary>
    public static bool IsPossibleOff(string? extras, string? kind) => extras switch
    {
        null => true,
        ExtraType.Wide => AllowsRuns(kind) || Find(kind) is Stumped or HitWicket,
        ExtraType.NoBall => AllowsRuns(kind) || Find(kind) == HitTheBallTwice,
        _ => AllowsRuns(kind)
    };

    public static bool CreditsBowler(string? kind)
    {
        return !string.IsNullOrWhiteSpace(kind)
            && !IsRetirement(kind)
            && Find(kind) is not (RunOut or ObstructingTheField or TimedOut);
    }
}
