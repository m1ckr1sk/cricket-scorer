namespace WebApi.Models.Matches;

using System.ComponentModel.DataAnnotations;
using WebApi.Entities;

public class UpdateRequest
{
    [Required]
    public string? Venue { get; set; }

    [Required]
    public DateTime? Date { get; set; }

    public string? Name { get; set; }

    public string? MatchType { get; set; }

    [Range(1, 200)]
    public int? OversPerInnings { get; set; }

    public DateTime? StartTime { get; set; }

    public int? HomeTeamId { get; set; }

    public int? AwayTeamId { get; set; }

    public int? TossWinnerTeamId { get; set; }

    public string? TossDecision { get; set; }

    public string? Status { get; set; }

    public string? Result { get; set; }

    // helpers

    private string? replaceEmptyWithNull(string? value)
    {
        // replace empty string with null to make field optional
        return string.IsNullOrEmpty(value) ? null : value;
    }
}
