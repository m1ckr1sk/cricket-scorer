namespace WebApi.Models.Teams;

using System.ComponentModel.DataAnnotations;
using WebApi.Entities;

public class CreateRequest
{
    [Required]
    public string? Name { get; set; }
}