namespace WebApi.Models.Players;

using System.ComponentModel.DataAnnotations;

public class CreateManyRequest
{
    [Required]
    public int? ClubId { get; set; }

    [Required]
    public List<string>? Names { get; set; }
}
