namespace WebApi.Entities;

public class MatchTeamSelection
{
    public int TeamSelectionId { get; set; }
    public int MatchId { get; set; }
    public int TeamId { get; set; }
    public int PlayerId { get; set; }
    public string? PlayerName { get; set; }
    public bool IsPlayingXi { get; set; }
    public bool IsCaptain { get; set; }
    public bool IsWicketKeeper { get; set; }
}
