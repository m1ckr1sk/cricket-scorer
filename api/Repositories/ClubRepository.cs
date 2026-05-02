namespace WebApi.Repositories;

using Dapper;
using WebApi.Entities;
using WebApi.Helpers;

public interface IClubRepository
{
    Task<IEnumerable<Club>> GetAll();
    Task<Club> GetById(int id);
    Task<int> Create(Club club);
    Task Update(Club club);
    Task Delete(int id);
    Task DeleteAll();
}

public class ClubRepository : IClubRepository
{
    private readonly DataContext _context;

    public ClubRepository(DataContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<Club>> GetAll()
    {
        using var connection = _context.CreateConnection();
        var sql = """
            SELECT
                club_id as ClubId,
                name as Name
            FROM Club
            ORDER BY name
        """;
        return await connection.QueryAsync<Club>(sql);
    }

    public async Task<Club> GetById(int id)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            SELECT
                club_id as ClubId,
                name as Name
            FROM Club
            WHERE club_id = @id
        """;
        return await connection.QuerySingleOrDefaultAsync<Club>(sql, new { id });
    }

    public async Task<int> Create(Club club)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            INSERT INTO Club (Name)
            VALUES (@Name);
            SELECT LAST_INSERT_ID();
        """;
        return await connection.ExecuteScalarAsync<int>(sql, club);
    }

    public async Task Update(Club club)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            UPDATE Club
            SET Name = @Name
            WHERE club_id = @ClubId
        """;
        await connection.ExecuteAsync(sql, club);
    }

    public async Task Delete(int id)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            DELETE FROM Club
            WHERE club_id = @id
        """;
        await connection.ExecuteAsync(sql, new { id });
    }

    public async Task DeleteAll()
    {
        using var connection = _context.CreateConnection();
        var sql = """
            DELETE FROM Club
        """;
        await connection.ExecuteAsync(sql);
    }
}
