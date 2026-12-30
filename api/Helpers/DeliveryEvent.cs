namespace WebApi.Helpers;

/// <summary>What a scorer can record, as sent by clients in any mix of capitals.</summary>
internal static class DeliveryEvent
{
    public const string Runs = "Runs";
    public const string Wicket = "Wicket";
    public const string Wide = ExtraType.Wide;
    public const string NoBall = ExtraType.NoBall;
    public const string Bye = ExtraType.Bye;
    public const string LegBye = ExtraType.LegBye;

    private static readonly string[] All = [Runs, Wicket, Wide, NoBall, Bye, LegBye];

    /// <summary>The usual spelling of an event, or null if there is no such event.</summary>
    public static string? Find(string? name)
        => All.FirstOrDefault(known => known.Equals(name?.Trim(), StringComparison.OrdinalIgnoreCase));
}
