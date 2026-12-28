namespace WebApi.Models.Matches;

using WebApi.Entities;

public class SetupResponse
{
    public Match Match { get; set; } = new();
    public List<SetupSelectionResponse> HomeTeamSelections { get; set; } = new();
    public List<SetupSelectionResponse> AwayTeamSelections { get; set; } = new();
    public bool CanStart { get; set; }
    /// <summary>Scoring has started, so the teams, players, toss and rules can no longer be changed.</summary>
    public bool IsLocked { get; set; }
    public List<string> ValidationErrors { get; set; } = new();
}
