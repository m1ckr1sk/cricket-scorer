namespace WebApi.Entities;

using System.Text.Json.Serialization;

public class Player
{
    public int PlayerId { get; set; }
    public string? Name { get; set; }
}