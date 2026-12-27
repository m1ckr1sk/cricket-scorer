namespace WebApi.Models.Matches;

using System.Text.Json;
using System.Text.Json.Serialization;
using WebApi.Helpers;

/// <summary>Keeps any fields the app does not use, so a match reads back as it was imported.</summary>
public abstract class CricsheetNode
{
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? OtherFields { get; set; }
}

public class CricsheetMatchDocument : CricsheetNode
{
    [JsonPropertyName("meta")]
    public CricsheetMeta? Meta { get; set; }

    [JsonPropertyName("info")]
    public CricsheetInfo? Info { get; set; }

    [JsonPropertyName("innings")]
    public List<CricsheetInnings> Innings { get; set; } = new();
}

public class CricsheetMeta : CricsheetNode
{
    [JsonPropertyName("data_version")]
    public string? DataVersion { get; set; }

    [JsonPropertyName("created")]
    public string? Created { get; set; }

    [JsonPropertyName("revision")]
    public int? Revision { get; set; }
}

public class CricsheetInfo : CricsheetNode
{
    [JsonPropertyName("balls_per_over")]
    public int? BallsPerOver { get; set; }

    [JsonPropertyName("dates")]
    public List<string> Dates { get; set; } = new();

    [JsonPropertyName("venue")]
    public string? Venue { get; set; }

    [JsonPropertyName("teams")]
    public List<string> Teams { get; set; } = new();

    [JsonPropertyName("match_type")]
    public string? MatchType { get; set; }

    [JsonPropertyName("gender")]
    public string? Gender { get; set; }

    [JsonPropertyName("event")]
    public CricsheetEvent? Event { get; set; }

    [JsonPropertyName("toss")]
    public CricsheetToss? Toss { get; set; }

    [JsonPropertyName("outcome")]
    public CricsheetOutcome? Outcome { get; set; }

    [JsonPropertyName("player_of_match")]
    public List<string> PlayerOfMatch { get; set; } = new();

    [JsonPropertyName("registry")]
    public CricsheetRegistry? Registry { get; set; }

    [JsonPropertyName("players")]
    public Dictionary<string, List<string>> Players { get; set; } = new();

    [JsonPropertyName("season")]
    [JsonConverter(typeof(FlexibleStringJsonConverter))]
    public string? Season { get; set; }

    [JsonPropertyName("team_type")]
    public string? TeamType { get; set; }

    [JsonPropertyName("overs")]
    public int? Overs { get; set; }

    [JsonPropertyName("city")]
    public string? City { get; set; }

    [JsonPropertyName("officials")]
    public CricsheetOfficials? Officials { get; set; }

    [JsonPropertyName("supersubs")]
    public Dictionary<string, string> Supersubs { get; set; } = new();
}

public class CricsheetEvent : CricsheetNode
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("match_number")]
    public int? MatchNumber { get; set; }

    [JsonPropertyName("group")]
    [JsonConverter(typeof(FlexibleStringJsonConverter))]
    public string? Group { get; set; }

    [JsonPropertyName("stage")]
    public string? Stage { get; set; }
}

public class CricsheetToss : CricsheetNode
{
    [JsonPropertyName("decision")]
    public string? Decision { get; set; }

    [JsonPropertyName("winner")]
    public string? Winner { get; set; }

    [JsonPropertyName("uncontested")]
    public bool? Uncontested { get; set; }
}

public class CricsheetOutcome : CricsheetNode
{
    [JsonPropertyName("winner")]
    public string? Winner { get; set; }

    [JsonPropertyName("result")]
    public string? Result { get; set; }

    [JsonPropertyName("by")]
    public CricsheetOutcomeBy? By { get; set; }

    [JsonPropertyName("method")]
    public string? Method { get; set; }

    [JsonPropertyName("eliminator")]
    public string? Eliminator { get; set; }

    [JsonPropertyName("bowl_out")]
    public string? BowlOut { get; set; }
}

public class CricsheetOutcomeBy : CricsheetNode
{
    [JsonPropertyName("innings")]
    public int? Innings { get; set; }

    [JsonPropertyName("runs")]
    public int? Runs { get; set; }

    [JsonPropertyName("wickets")]
    public int? Wickets { get; set; }
}

public class CricsheetRegistry : CricsheetNode
{
    [JsonPropertyName("people")]
    public Dictionary<string, string> People { get; set; } = new();

    /// <summary>Venue names and their Cricsheet ids. Added in version 1.3.0.</summary>
    [JsonPropertyName("venues")]
    public Dictionary<string, string>? Venues { get; set; }
}

public class CricsheetOfficials : CricsheetNode
{
    [JsonPropertyName("match_referees")]
    public List<string> MatchReferees { get; set; } = new();

    [JsonPropertyName("reserve_umpires")]
    public List<string> ReserveUmpires { get; set; } = new();

    [JsonPropertyName("tv_umpires")]
    public List<string> TvUmpires { get; set; } = new();

    [JsonPropertyName("umpires")]
    public List<string> Umpires { get; set; } = new();
}

public class CricsheetInnings : CricsheetNode
{
    [JsonPropertyName("team")]
    public string? Team { get; set; }

    [JsonPropertyName("overs")]
    public List<CricsheetOver> Overs { get; set; } = new();

    [JsonPropertyName("absent_hurt")]
    public List<string> AbsentHurt { get; set; } = new();

    [JsonPropertyName("penalty_runs")]
    public CricsheetPenaltyRuns? PenaltyRuns { get; set; }

    [JsonPropertyName("declared")]
    public bool? Declared { get; set; }

    [JsonPropertyName("forfeited")]
    public bool? Forfeited { get; set; }

    [JsonPropertyName("target")]
    public CricsheetTarget? Target { get; set; }

    [JsonPropertyName("super_over")]
    public bool? SuperOver { get; set; }
}

public class CricsheetPenaltyRuns : CricsheetNode
{
    [JsonPropertyName("pre")]
    public int? Pre { get; set; }

    [JsonPropertyName("post")]
    public int? Post { get; set; }
}

public class CricsheetTarget : CricsheetNode
{
    /// <summary>Can be part of an over, such as 12.3.</summary>
    [JsonPropertyName("overs")]
    public decimal? Overs { get; set; }

    [JsonPropertyName("runs")]
    public int? Runs { get; set; }
}

public class CricsheetOver : CricsheetNode
{
    [JsonPropertyName("over")]
    public int? OverNumber { get; set; }

    [JsonPropertyName("deliveries")]
    public List<CricsheetDelivery> Deliveries { get; set; } = new();
}

public class CricsheetDelivery : CricsheetNode
{
    /// <summary>Over and ball, such as 0.1. Required from version 1.2.0.</summary>
    [JsonPropertyName("actual_delivery")]
    public string? ActualDelivery { get; set; }

    [JsonPropertyName("batter")]
    public string? Batter { get; set; }

    [JsonPropertyName("bowler")]
    public string? Bowler { get; set; }

    [JsonPropertyName("non_striker")]
    public string? NonStriker { get; set; }

    [JsonPropertyName("runs")]
    public CricsheetRuns? Runs { get; set; }

    [JsonPropertyName("extras")]
    public CricsheetExtras? Extras { get; set; }

    [JsonPropertyName("wickets")]
    public List<CricsheetWicket> Wickets { get; set; } = new();
}

public class CricsheetRuns : CricsheetNode
{
    [JsonPropertyName("batter")]
    public int? Batter { get; set; }

    [JsonPropertyName("extras")]
    public int? Extras { get; set; }

    [JsonPropertyName("total")]
    public int? Total { get; set; }

    [JsonPropertyName("non_boundary")]
    public bool? NonBoundary { get; set; }
}

public class CricsheetExtras : CricsheetNode
{
    [JsonPropertyName("byes")]
    public int? Byes { get; set; }

    [JsonPropertyName("legbyes")]
    public int? LegByes { get; set; }

    [JsonPropertyName("noballs")]
    public int? NoBalls { get; set; }

    [JsonPropertyName("penalty")]
    public int? Penalty { get; set; }

    [JsonPropertyName("wides")]
    public int? Wides { get; set; }
}

public class CricsheetWicket : CricsheetNode
{
    [JsonPropertyName("kind")]
    public string? Kind { get; set; }

    [JsonPropertyName("player_out")]
    public string? PlayerOut { get; set; }

    [JsonPropertyName("fielders")]
    public List<CricsheetWicketFielder> Fielders { get; set; } = new();
}

public class CricsheetWicketFielder : CricsheetNode
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("substitute")]
    public bool? Substitute { get; set; }
}
