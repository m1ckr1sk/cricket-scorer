namespace WebApi.Repositories;

using Dapper;
using WebApi.Entities;
using WebApi.Helpers;

public interface IUserRepository
{
    Task<UserAccount?> GetByUsername(string username);
    Task UpdatePassword(int userId, string passwordHash);
}

public class UserRepository : IUserRepository
{
    private readonly DataContext _context;

    public UserRepository(DataContext context)
    {
        _context = context;
    }

    public async Task<UserAccount?> GetByUsername(string username)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            SELECT
                user_id as UserId,
                username as Username,
                password_hash as PasswordHash,
                role as Role
            FROM AppUser
            WHERE username = @username
        """;

        return await connection.QuerySingleOrDefaultAsync<UserAccount>(sql, new { username });
    }

    public async Task UpdatePassword(int userId, string passwordHash)
    {
        using var connection = _context.CreateConnection();
        await connection.ExecuteAsync(
            "UPDATE AppUser SET password_hash = @passwordHash WHERE user_id = @userId",
            new { userId, passwordHash });
    }
}
