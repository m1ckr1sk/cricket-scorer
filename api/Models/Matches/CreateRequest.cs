namespace WebApi.Models.Matches;

using System.ComponentModel.DataAnnotations;
using WebApi.Entities;

public class CreateRequest
{
    [MaxLength(100)]
    public string? Name { get; set; }

    [MaxLength(20)]
    public string? MatchType { get; set; }

    [Range(1, 200)]
    public int? OversPerInnings { get; set; }

    [Required]
    [MaxLength(100)]
    public string? Venue { get; set; }

    [Required]
    public DateTime? Date { get; set; }

    public DateTime? StartTime { get; set; }

    public int? HomeTeamId { get; set; }

    public int? AwayTeamId { get; set; }

    public int? TossWinnerTeamId { get; set; }

    [RegularExpression("^(?i:bat|bowl|field)$", ErrorMessage = "The toss decision must be Bat, Bowl or Field.")]
    public string? TossDecision { get; set; }
}
