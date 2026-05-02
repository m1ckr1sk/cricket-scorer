namespace WebApi.Models.Matches;

using WebApi.Entities;

public class SetupResponse
{
    public Match Match { get; set; } = new();
    public List<SetupSelectionResponse> HomeTeamSelections { get; set; } = new();
    public List<SetupSelectionResponse> AwayTeamSelections { get; set; } = new();
    public bool CanStart { get; set; }
    public List<string> ValidationErrors { get; set; } = new();
}
