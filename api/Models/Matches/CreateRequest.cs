namespace WebApi.Models.Matches;

using System.ComponentModel.DataAnnotations;
using WebApi.Entities;

public class CreateRequest
{
    [Required]
    public string? Venue { get; set; }

    [Required]
    public DateTime? Date { get; set; }
}