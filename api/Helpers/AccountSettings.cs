namespace WebApi.Helpers;

public class AccountSettings
{
    /// <summary>
    /// Uses the published passwords in the README. Only for local development and automated tests.
    /// </summary>
    public bool UseDevelopmentPasswords { get; set; }

    public string AdminPassword { get; set; } = string.Empty;

    public string ScorerPassword { get; set; } = string.Empty;
}
