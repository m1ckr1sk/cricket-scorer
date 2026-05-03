namespace WebApi.Models.Clubs;

using System.ComponentModel.DataAnnotations;

public class CreateRequest
{
    [Required]
    [MaxLength(200)]
    public string? Name { get; set; }
}
