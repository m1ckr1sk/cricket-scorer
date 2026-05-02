namespace WebApi.Models.Matches;

using System.ComponentModel.DataAnnotations;
using WebApi.Entities;

public class UpdateRequest
{
    [Required]
    public string? Venue { get; set; }

    [Required]
    public DateTime? Date { get; set; }

    public string? Result { get; set; }

    // helpers

    private string? replaceEmptyWithNull(string? value)
    {
        // replace empty string with null to make field optional
        return string.IsNullOrEmpty(value) ? null : value;
    }
}