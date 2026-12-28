namespace WebApi.Models.Clubs;

using System.ComponentModel.DataAnnotations;

public class CreateRequest
{
    [Required]
    [MaxLength(100)]
    public string? Name { get; set; }
}
