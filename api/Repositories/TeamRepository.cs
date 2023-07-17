namespace WebApi.Repositories;

using Dapper;
using WebApi.Entities;
using WebApi.Helpers;

public interface ITeamRepository
{
    Task<IEnumerable<Team>> GetAll();
    Task<Team> GetById(int id);
    Task Create(Team team);
    Task Update(Team team);
    Task Delete(int id);
}

public class TeamRepository : ITeamRepository
{
    private DataContext _context;

    public TeamRepository(DataContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<Team>> GetAll()
    {
        using var connection = _context.CreateConnection();
        var sql = """
            SELECT * FROM Team
        """;
        return await connection.QueryAsync<Team>(sql);
    }

    public async Task<Team> GetById(int id)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            SELECT * FROM Team 
            WHERE Id = @id
        """;
        return await connection.QuerySingleOrDefaultAsync<Team>(sql, new { id });
    }

    public async Task Create(Team team)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            INSERT INTO Team (Name)
            VALUES (@Name)
        """;
        await connection.ExecuteAsync(sql, team);
    }

    public async Task Update(Team team)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            UPDATE Team 
            SET Name = @Name,
            WHERE Id = @Id
        """;
        await connection.ExecuteAsync(sql, team);
    }

    public async Task Delete(int id)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            DELETE FROM Team 
            WHERE Id = @id
        """;
        await connection.ExecuteAsync(sql, new { id });
    }
}