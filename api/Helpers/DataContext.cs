namespace WebApi.Helpers;

using System.Data;
using BCrypt.Net;
using Dapper;
using Microsoft.Extensions.Options;
using MySql.Data.MySqlClient;

public class DataContext
{
    private DbSettings _dbSettings;

    public DataContext(IOptions<DbSettings> dbSettings)
    {
        _dbSettings = dbSettings.Value;
    }

    public IDbConnection CreateConnection()
    {
        var connectionString = $"Server={_dbSettings.Server}; Port={_dbSettings.Port}; Database={_dbSettings.Database}; Uid={_dbSettings.UserId}; Pwd={_dbSettings.Password};";
        return new MySqlConnection(connectionString);
    }

    public async Task Init()
    {
        using var connection = (MySqlConnection)CreateConnection();
        await connection.OpenAsync();

        var createUserTableSql = """
            CREATE TABLE IF NOT EXISTS AppUser (
                user_id INT PRIMARY KEY AUTO_INCREMENT,
                username VARCHAR(50) NOT NULL UNIQUE,
                password_hash VARCHAR(255) NOT NULL,
                role VARCHAR(20) NOT NULL
            );
        """;

        await connection.ExecuteAsync(createUserTableSql);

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
