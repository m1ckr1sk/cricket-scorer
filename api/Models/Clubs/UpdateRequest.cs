namespace WebApi.Models.Clubs;

using System.ComponentModel.DataAnnotations;

public class UpdateRequest
{
    [MaxLength(200)]
    public string? Name { get; set; }
}
