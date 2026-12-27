namespace WebApi.Models.Matches;

using System.Text.Json;

public class MatchRulesSettings
{
    public int PlayersPerSide { get; set; } = 11;
    public int BallsPerOver { get; set; } = 6;
    public string Gender { get; set; } = "male";
    public string BallType { get; set; } = "Red";
    public string PitchCondition { get; set; } = "Green";
    public string WeatherPreset { get; set; } = "Sunny";
    public int? BowlerOverLimit { get; set; }
    public int WideRunsValue { get; set; } = 1;
    public int NoBallRunsValue { get; set; } = 1;
    public bool RebowlNoBalls { get; set; } = true;
    public bool RebowlNoBallsInLastOverOnly { get; set; }
    public bool RebowlWides { get; set; } = true;
    public bool RebowlWidesInLastOverOnly { get; set; }
    public int? MaxBallsPerBatter { get; set; }
    public int? MaxRunsPerBatter { get; set; }
    public bool LastManStanding { get; set; }

    public static MatchRulesSettings FromSetupRequest(SetupRequest request)
    {
        var settings = new MatchRulesSettings
        {
            PlayersPerSide = request.PlayersPerSide,
            BallsPerOver = request.BallsPerOver,
            Gender = request.Gender,
            BallType = request.BallType,
            PitchCondition = request.PitchCondition,
            WeatherPreset = request.WeatherPreset,
            BowlerOverLimit = request.BowlerOverLimit,
            WideRunsValue = request.WideRunsValue,
            NoBallRunsValue = request.NoBallRunsValue,
            RebowlNoBalls = request.RebowlNoBalls,
            RebowlNoBallsInLastOverOnly = request.RebowlNoBallsInLastOverOnly,
            RebowlWides = request.RebowlWides,
            RebowlWidesInLastOverOnly = request.RebowlWidesInLastOverOnly,
            MaxBallsPerBatter = request.MaxBallsPerBatter,
            MaxRunsPerBatter = request.MaxRunsPerBatter,
            LastManStanding = request.LastManStanding
        };

        settings.Normalize();
        return settings;
    }

    public static MatchRulesSettings FromJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return new MatchRulesSettings();

        try
        {
            var settings = JsonSerializer.Deserialize<MatchRulesSettings>(json) ?? new MatchRulesSettings();
            settings.Normalize();
            return settings;
        }
        catch
        {
            return new MatchRulesSettings();
        }
    }

    public string ToJson()
    {
        Normalize();
        return JsonSerializer.Serialize(this);
    }

    private void Normalize()
    {
        PlayersPerSide = Clamp(PlayersPerSide, 1, 15, 11);
        BallsPerOver = Clamp(BallsPerOver, 1, 12, 6);
        BowlerOverLimit = NormalizeOptional(BowlerOverLimit, 1, 100);
        WideRunsValue = Clamp(WideRunsValue, 1, 20, 1);
        NoBallRunsValue = Clamp(NoBallRunsValue, 1, 20, 1);
        MaxBallsPerBatter = NormalizeOptional(MaxBallsPerBatter, 1, 500);
        MaxRunsPerBatter = NormalizeOptional(MaxRunsPerBatter, 1, 1000);

        Gender = Gender == "female" ? "female" : "male";
        BallType = NormalizeText(BallType, "Red");
        PitchCondition = NormalizeText(PitchCondition, "Green");
        WeatherPreset = NormalizeText(WeatherPreset, "Sunny");

        if (RebowlNoBalls)
            RebowlNoBallsInLastOverOnly = false;

        if (RebowlWides)
            RebowlWidesInLastOverOnly = false;
    }

    private static int Clamp(int value, int min, int max, int fallback)
    {
        if (value <= 0)
            return fallback;

        if (value < min)
            return min;

        if (value > max)
            return max;

        return value;
    }

    private static int? NormalizeOptional(int? value, int min, int max)
    {
        if (!value.HasValue)
            return null;

        if (value.Value < min)
            return min;

        if (value.Value > max)
            return max;

        return value;
    }

    private static string NormalizeText(string? value, string fallback)
    {
        if (string.IsNullOrWhiteSpace(value))
            return fallback;

        return value.Trim();
    }
}
