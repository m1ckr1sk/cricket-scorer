namespace WebApi.Models.Matches;

public class SetupSelectionResponse
{
    public int PlayerId { get; set; }
    public string? PlayerName { get; set; }
    public bool IsPlayingXi { get; set; }
    public bool IsCaptain { get; set; }
    public bool IsWicketKeeper { get; set; }
}
