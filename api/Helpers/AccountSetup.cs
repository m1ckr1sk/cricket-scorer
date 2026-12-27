namespace WebApi.Helpers;

using BCrypt.Net;
using Dapper;
using Microsoft.Extensions.Options;
using Npgsql;

/// <summary>
/// Makes sure the admin and scorer accounts exist. A configured password is applied once, so a
/// password changed in the app is kept until the configured one is changed.
/// </summary>
public class AccountSetup
{
    private readonly DataContext _context;
    private readonly AccountSettings _settings;

    public AccountSetup(DataContext context, IOptions<AccountSettings> settings)
    {
        _context = context;
        _settings = settings.Value;
    }

    public async Task Run()
    {
        var adminPassword = PasswordFor("AdminPassword", _settings.AdminPassword, "admin123!");
        var scorerPassword = PasswordFor("ScorerPassword", _settings.ScorerPassword, "scorer123!");

        using var connection = _context.CreateConnection();
        await connection.OpenAsync();
        await ApplyPassword(connection, "admin", "admin", adminPassword);
        await ApplyPassword(connection, "scorer", "scorer", scorerPassword);
    }

    private string PasswordFor(string key, string configured, string developmentPassword)
    {
        if (!string.IsNullOrWhiteSpace(configured))
            return configured;

        if (_settings.UseDevelopmentPasswords)
            return developmentPassword;

        throw new InvalidOperationException(
            $"Accounts:{key} configuration is missing. Supply it, or set Accounts:UseDevelopmentPasswords for local development.");
    }

    private static async Task ApplyPassword(NpgsqlConnection connection, string username, string role, string password)
    {
        var lastConfiguredHash = await connection.ExecuteScalarAsync<string?>(
            "SELECT configured_password_hash FROM AppUser WHERE username = @username",
            new { username });

        if (lastConfiguredHash != null && BCrypt.Verify(password, lastConfiguredHash))
            return;

        // One statement, so instances starting at the same time cannot clash.
        await connection.ExecuteAsync(
            """
                INSERT INTO AppUser (username, password_hash, role, configured_password_hash)
                VALUES (@username, @passwordHash, @role, @passwordHash)
                ON CONFLICT (username) DO UPDATE
                SET password_hash = excluded.password_hash,
                    configured_password_hash = excluded.configured_password_hash
            """,
            new { username, role, passwordHash = BCrypt.HashPassword(password) });
    }
}
