namespace WebApi.Models.Matches;

using System.ComponentModel.DataAnnotations;
using WebApi.Entities;

public class UpdateRequest
{
    [Required]
    [MaxLength(100)]
    public string? Venue { get; set; }

    [Required]
    public DateTime? Date { get; set; }

    [MaxLength(100)]
    public string? Name { get; set; }

    [MaxLength(20)]
    public string? MatchType { get; set; }

    [Range(1, 200)]
    public int? OversPerInnings { get; set; }

    public DateTime? StartTime { get; set; }

    public int? HomeTeamId { get; set; }

    public int? AwayTeamId { get; set; }

    public int? TossWinnerTeamId { get; set; }

    [RegularExpression("^(?i:bat|bowl|field)$", ErrorMessage = "The toss decision must be Bat, Bowl or Field.")]
    public string? TossDecision { get; set; }

    /// <summary>Only accepted when it is the current status, which follows the setup and the scoring.</summary>
    public string? Status { get; set; }

    [MaxLength(200)]
    public string? Result { get; set; }

    // helpers

    private string? replaceEmptyWithNull(string? value)
    {
        // replace empty string with null to make field optional
        return string.IsNullOrEmpty(value) ? null : value;
    }
}
