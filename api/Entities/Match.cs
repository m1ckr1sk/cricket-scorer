namespace WebApi.Entities;

using System.Text.Json.Serialization;

public class Match
{
    public int Id { get; set; }
    public string? Venue { get; set; }
    public DateTime? Date { get; set; }
    public string? Result { get; set; }
}