namespace WebApi.Models.Matches;

using System.ComponentModel.DataAnnotations;

public class SetupRequest
{
    [Required]
    [MaxLength(100)]
    public string? Name { get; set; }

    [Required]
    [MaxLength(20)]
    public string? MatchType { get; set; }

    [Required]
    [Range(1, 200)]
    public int? OversPerInnings { get; set; }

    [Range(1, 15)]
    public int PlayersPerSide { get; set; } = 11;

    [Range(1, 12)]
    public int BallsPerOver { get; set; } = 6;

    [Required]
    [MaxLength(100)]
    public string? Venue { get; set; }

    /// <summary>Required by the Cricsheet format, which only has these two values.</summary>
    [RegularExpression("^(male|female)$")]
    public string Gender { get; set; } = "male";

    [MaxLength(20)]
    public string BallType { get; set; } = "Red";

    [MaxLength(20)]
    public string PitchCondition { get; set; } = "Green";

    [MaxLength(20)]
    public string WeatherPreset { get; set; } = "Sunny";

    [Range(1, 100)]
    public int? BowlerOverLimit { get; set; }

    [Range(1, 20)]
    public int WideRunsValue { get; set; } = 1;

    [Range(1, 20)]
    public int NoBallRunsValue { get; set; } = 1;

    public bool RebowlNoBalls { get; set; } = true;
    public bool RebowlNoBallsInLastOverOnly { get; set; }
    public bool RebowlWides { get; set; } = true;
    public bool RebowlWidesInLastOverOnly { get; set; }

    [Range(1, 500)]
    public int? MaxBallsPerBatter { get; set; }

    [Range(1, 1000)]
    public int? MaxRunsPerBatter { get; set; }

    public bool LastManStanding { get; set; }

    [Required]
    public DateTime? Date { get; set; }

    [Required]
    public DateTime? StartTime { get; set; }

    [Required]
    public int? HomeTeamId { get; set; }

    [Required]
    public int? AwayTeamId { get; set; }

    public int? TossWinnerTeamId { get; set; }

    [RegularExpression("^(?i:bat|bowl|field)$", ErrorMessage = "The toss decision must be Bat, Bowl or Field.")]
    public string? TossDecision { get; set; }

    public List<SetupPlayerSelectionRequest> HomeTeamSelections { get; set; } = new();

    public List<SetupPlayerSelectionRequest> AwayTeamSelections { get; set; } = new();
}
