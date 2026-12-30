namespace WebApi.Helpers;

/// <summary>The statuses of a match, as stored and as sent to clients.</summary>
internal static class MatchStatus
{
    public const string Draft = "Draft";
    /// <summary>Only the toss is missing.</summary>
    public const string TeamsReady = "TeamsReady";
    public const string ReadyToStart = "ReadyToStart";
    public const string Live = "Live";
    public const string InningsBreak = "InningsBreak";
    public const string Paused = "Paused";
    /// <summary>Played to a result, or ended early.</summary>
    public const string Completed = "Completed";
}
