namespace WebApi.Helpers;

using System.Data;
using BCrypt.Net;
using Dapper;
using Microsoft.Extensions.Options;
using Npgsql;

public class DataContext
{
    private readonly DbSettings _dbSettings;

    public DataContext(IOptions<DbSettings> dbSettings)
    {
        _dbSettings = dbSettings.Value;
    }

    public NpgsqlConnection CreateConnection()
    {
        var connectionStringBuilder = new NpgsqlConnectionStringBuilder
        {
            Host = RequireSetting(_dbSettings.Server, "DbSettings:Server"),
            Port = int.TryParse(_dbSettings.Port, out var port) ? port : 5432,
            Database = RequireSetting(_dbSettings.Database, "DbSettings:Database"),
            Username = RequireSetting(_dbSettings.UserId, "DbSettings:UserId"),
            Password = RequireSetting(_dbSettings.Password, "DbSettings:Password")
        };

        if (!string.IsNullOrWhiteSpace(_dbSettings.SslMode))
        {
            if (!Enum.TryParse<SslMode>(_dbSettings.SslMode, ignoreCase: true, out var sslMode))
            {
                throw new InvalidOperationException($"Unsupported DbSettings:SslMode value '{_dbSettings.SslMode}'.");
            }

            connectionStringBuilder.SslMode = sslMode;
        }

        return new NpgsqlConnection(connectionStringBuilder.ConnectionString);
    }

    private static string RequireSetting(string? value, string key)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException($"{key} configuration is missing. Supply it via configuration or environment variables.");
        }

        return value;
    }

    public async Task Init()
    {
        using var connection = CreateConnection();
        await connection.OpenAsync();

        await EnsureUserExists(connection, "admin", "admin123!", "admin");
        await EnsureUserExists(connection, "scorer", "scorer123!", "scorer");
    }

    private static async Task EnsureUserExists(IDbConnection connection, string username, string password, string role)
    {
        var existingUserCount = await connection.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM AppUser WHERE username = @username",
            new { username });

        if (existingUserCount > 0)
            return;

        await connection.ExecuteAsync(
            """
                INSERT INTO AppUser (username, password_hash, role)
                VALUES (@username, @passwordHash, @role)
            """,
            new
            {
                username,
                passwordHash = BCrypt.HashPassword(password),
                role
            });
    }
}
