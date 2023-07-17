namespace WebApi.Repositories;

using Dapper;
using WebApi.Entities;
using WebApi.Helpers;

public interface IPlayerRepository
{
    Task<IEnumerable<Player>> GetAll();
    Task<Player> GetById(int id);
    Task Create(Player team);
    Task Update(Player team);
    Task Delete(int id);
}

public class PlayerRepository : IPlayerRepository
{
    private DataContext _context;

    public PlayerRepository(DataContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<Player>> GetAll()
    {
        using var connection = _context.CreateConnection();
        var sql = """
            SELECT * FROM Player
        """;
        return await connection.QueryAsync<Player>(sql);
    }

    public async Task<Player> GetById(int id)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            SELECT * FROM Player 
            WHERE Id = @id
        """;
        return await connection.QuerySingleOrDefaultAsync<Player>(sql, new { id });
    }

    public async Task Create(Player team)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            INSERT INTO Player (Name)
            VALUES (@Name)
        """;
        await connection.ExecuteAsync(sql, team);
    }

    public async Task Update(Player team)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            UPDATE Player 
            SET Name = @Name,
            WHERE Id = @Id
        """;
        await connection.ExecuteAsync(sql, team);
    }

    public async Task Delete(int id)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            DELETE FROM Player 
            WHERE Id = @id
        """;
        await connection.ExecuteAsync(sql, new { id });
    }
}