namespace WebApi.Helpers;

/// <summary>Scoring rules for how a batter leaves the crease, shared by live scoring and imported matches.</summary>
internal static class Dismissals
{
    private static readonly string[] KnownKinds =
    [
        "Bowled", "Caught", "Caught and bowled", "LBW", "Run out", "Stumped", "Hit wicket", "Hit the ball twice",
        "Obstructing the field", "Timed out", "Retired hurt", "Retired not out", "Retired out"
    ];

    /// <summary>The usual spelling of a dismissal, or null if it is not a real one.</summary>
    public static string? Find(string kind) =>
        KnownKinds.FirstOrDefault(known => known.Equals(kind.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>The batter left without being out: it is not a wicket, and they may bat again.</summary>
    public static bool IsRetiredNotOut(string? kind) => Normalize(kind) is "retired hurt" or "retired not out";

    public static bool IsRetirement(string? kind) => IsRetiredNotOut(kind) || Normalize(kind) == "retired out";

    /// <summary>The batters may have completed runs before the wicket fell.</summary>
    public static bool AllowsRuns(string? kind) => Normalize(kind) is "run out" or "obstructing the field";

    public static bool CanBeNonStriker(string? kind) => AllowsRuns(kind) || IsRetirement(kind);

    /// <summary>Whether a batter can be out this way off a ball with these extras, or none.</summary>
    public static bool IsPossibleOff(string? extras, string? kind) => extras switch
    {
        null => true,
        "Wide" => AllowsRuns(kind) || Normalize(kind) is "stumped" or "hit wicket",
        "NoBall" => AllowsRuns(kind) || Normalize(kind) == "hit the ball twice",
        _ => AllowsRuns(kind)
    };

    public static bool CreditsBowler(string? kind)
    {
        return !string.IsNullOrWhiteSpace(kind)
            && !IsRetirement(kind)
            && Normalize(kind) is not ("run out" or "obstructing the field" or "timed out");
    }

    private static string? Normalize(string? kind) => kind?.Trim().ToLowerInvariant();
}
