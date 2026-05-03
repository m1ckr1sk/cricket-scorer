namespace WebApi.Models.Matches;

using System.ComponentModel.DataAnnotations;

public class SetupRequest
{
    [Required]
    [MaxLength(200)]
    public string? Name { get; set; }

    [Required]
    [MaxLength(100)]
    public string? MatchType { get; set; }

    [Required]
    [Range(1, 200)]
    public int? OversPerInnings { get; set; }

    [Required]
    [MaxLength(200)]
    public string? Venue { get; set; }

    [Required]
    public DateTime? Date { get; set; }

    [Required]
    public DateTime? StartTime { get; set; }

    [Required]
    public int? HomeTeamId { get; set; }

    [Required]
    public int? AwayTeamId { get; set; }

    public int? TossWinnerTeamId { get; set; }

    [MaxLength(50)]
    public string? TossDecision { get; set; }

    public List<SetupPlayerSelectionRequest> HomeTeamSelections { get; set; } = new();

    public List<SetupPlayerSelectionRequest> AwayTeamSelections { get; set; } = new();
}
