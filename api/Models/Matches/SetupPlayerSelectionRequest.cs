namespace WebApi.Models.Matches;

using System.ComponentModel.DataAnnotations;

public class SetupPlayerSelectionRequest
{
    [Required]
    public int? PlayerId { get; set; }

    public bool IsCaptain { get; set; }

    public bool IsWicketKeeper { get; set; }

    public bool IsPlayingXi { get; set; } = true;
}
