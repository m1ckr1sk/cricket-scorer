namespace WebApi.Helpers;

/// <summary>Scoring rules for how a batter leaves the crease, shared by live scoring and imported matches.</summary>
internal static class Dismissals
{
    /// <summary>The batter left without being out: it is not a wicket, and they may bat again.</summary>
    public static bool IsRetiredNotOut(string? kind) => Normalize(kind) is "retired hurt" or "retired not out";

    public static bool IsRetirement(string? kind) => IsRetiredNotOut(kind) || Normalize(kind) == "retired out";

    public static bool CreditsBowler(string? kind)
    {
        return !string.IsNullOrWhiteSpace(kind)
            && !IsRetirement(kind)
            && Normalize(kind) is not ("run out" or "obstructing the field" or "timed out");
    }

    private static string? Normalize(string? kind) => kind?.Trim().ToLowerInvariant();
}
