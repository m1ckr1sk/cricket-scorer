namespace WebApi.Models.Players;

using System.ComponentModel.DataAnnotations;
using WebApi.Entities;

public class CreateRequest
{
    [Required]
    [MaxLength(100)]
    public string? Name { get; set; }

    [Required]
    public int? ClubId { get; set; }
}
