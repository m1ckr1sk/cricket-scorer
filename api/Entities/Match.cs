namespace WebApi.Entities;

using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;
using System.Xml.Linq;
 
public class Match
{
    public int MatchId { get; set; }
    public string? Venue { get; set; }
    public DateTime? Date { get; set; }
    public string? Result { get; set; }
}