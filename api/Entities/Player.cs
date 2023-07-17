namespace WebApi.Entities;

using System.Text.Json.Serialization;

public class Player
{
    public int Id { get; set; }
    public string? Name { get; set; }
}