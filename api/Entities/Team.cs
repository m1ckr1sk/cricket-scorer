namespace WebApi.Entities;

using System.Text.Json.Serialization;

public class Team
{
    public int TeamId { get; set; }
    public string? Name { get; set; }
    public int ClubId { get; set; }
    public string? ClubName { get; set; }
}
