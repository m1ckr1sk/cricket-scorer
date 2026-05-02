namespace WebApi.Models.Clubs;

using System.ComponentModel.DataAnnotations;

public class CreateRequest
{
    [Required]
    public string? Name { get; set; }
}
