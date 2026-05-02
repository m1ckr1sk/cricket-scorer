namespace WebApi.Repositories;

using Dapper;
using WebApi.Entities;
using WebApi.Helpers;

public interface IPlayerRepository
{
    Task<IEnumerable<Player>> GetAll();
    Task<Player> GetById(int id);
    Task<int> Create(Player team);
    Task Update(Player team);
    Task Delete(int id);
    Task DeleteAll();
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
            SELECT
                p.player_id as PlayerId,
                p.name as Name,
                p.club_id as ClubId,
                c.name as ClubName
            FROM Player p
            INNER JOIN Club c ON c.club_id = p.club_id
            ORDER BY c.name, p.name
        """;
        return await connection.QueryAsync<Player>(sql);
    }

    public async Task<Player> GetById(int id)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            SELECT
                p.player_id as PlayerId,
                p.name as Name,
                p.club_id as ClubId,
                c.name as ClubName
            FROM Player p
            INNER JOIN Club c ON c.club_id = p.club_id
            WHERE p.player_id = @id
        """;
        return await connection.QuerySingleOrDefaultAsync<Player>(sql, new { id });
    }

    public async Task<int> Create(Player team)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            INSERT INTO Player (Name, Club_Id)
            VALUES (@Name, @ClubId);
            SELECT LAST_INSERT_ID();
        """;
        return await connection.ExecuteScalarAsync<int>(sql, team);
    }

    public async Task Update(Player team)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            UPDATE Player 
            SET Name = @Name,
                Club_Id = @ClubId
            WHERE player_id = @PlayerId
        """;
        await connection.ExecuteAsync(sql, team);
    }

    public async Task Delete(int id)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            DELETE FROM Player 
            WHERE player_id = @id
        """;
        await connection.ExecuteAsync(sql, new { id });
    }

    public async Task DeleteAll()
    {
        using var connection = _context.CreateConnection();
        var sql = """
            DELETE FROM Player
        """;
        await connection.ExecuteAsync(sql);
    }
}
