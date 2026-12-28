namespace WebApi.Models.Clubs;

using System.ComponentModel.DataAnnotations;

public class UpdateRequest
{
    [MaxLength(100)]
    public string? Name { get; set; }
}
