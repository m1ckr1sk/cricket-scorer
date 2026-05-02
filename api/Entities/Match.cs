namespace WebApi.Entities;

using System.Text.Json.Serialization;

public class Match
{
    public int MatchId { get; set; }
    public string? Name { get; set; }
    public string? MatchType { get; set; }
    public int? OversPerInnings { get; set; }
    public string? Venue { get; set; }
    public DateTime? Date { get; set; }
    public DateTime? StartTime { get; set; }
    public int? HomeTeamId { get; set; }
    public int? AwayTeamId { get; set; }
    public int? TossWinnerTeamId { get; set; }
    public string? TossDecision { get; set; }
    public string? Status { get; set; }
    public string? Result { get; set; }

    [JsonIgnore]
    public string? CricsheetJson { get; set; }
}
