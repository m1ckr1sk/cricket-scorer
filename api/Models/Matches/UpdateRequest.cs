namespace WebApi.Models.Matches;

using System.ComponentModel.DataAnnotations;
using WebApi.Entities;

public class UpdateRequest
{
    [Required]
    [MaxLength(200)]
    public string? Venue { get; set; }

    [Required]
    public DateTime? Date { get; set; }

    [MaxLength(200)]
    public string? Name { get; set; }

    [MaxLength(100)]
    public string? MatchType { get; set; }

    [Range(1, 200)]
    public int? OversPerInnings { get; set; }

    public DateTime? StartTime { get; set; }

    public int? HomeTeamId { get; set; }

    public int? AwayTeamId { get; set; }

    public int? TossWinnerTeamId { get; set; }

    [MaxLength(50)]
    public string? TossDecision { get; set; }

    [MaxLength(50)]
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
