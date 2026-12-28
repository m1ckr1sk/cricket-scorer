namespace WebApi.Repositories;

using Dapper;
using WebApi.Entities;
using WebApi.Helpers;

public interface ITeamRepository
{
    Task<IEnumerable<Team>> GetAll();
    Task<Team> GetById(int id);
    Task<Dictionary<int, Team>> GetByIds(IEnumerable<int> ids);
    Task<int> Create(Team team);
    Task Update(Team team);
    Task Delete(int id);
    Task DeleteAll();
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
            SELECT
                t.team_id as TeamId,
                t.name as Name,
                t.club_id as ClubId,
                c.name as ClubName
            FROM Team t
            INNER JOIN Club c ON c.club_id = t.club_id
            ORDER BY c.name, t.name
        """;
        return await connection.QueryAsync<Team>(sql);
    }

    public async Task<Team> GetById(int id)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            SELECT
                t.team_id as TeamId,
                t.name as Name,
                t.club_id as ClubId,
                c.name as ClubName
            FROM Team t
            INNER JOIN Club c ON c.club_id = t.club_id
            WHERE t.team_id = @id
        """;
        return await connection.QuerySingleOrDefaultAsync<Team>(sql, new { id });
    }

    public async Task<Dictionary<int, Team>> GetByIds(IEnumerable<int> ids)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            SELECT
                t.team_id as TeamId,
                t.name as Name,
                t.club_id as ClubId,
                c.name as ClubName
            FROM Team t
            INNER JOIN Club c ON c.club_id = t.club_id
            WHERE t.team_id = ANY(@ids)
        """;
        return (await connection.QueryAsync<Team>(sql, new { ids = ids.ToArray() })).ToDictionary(team => team.TeamId);
    }

    public async Task<int> Create(Team team)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            INSERT INTO Team (Name, Club_Id)
            VALUES (@Name, @ClubId)
            RETURNING team_id;
        """;
        return await connection.ExecuteScalarAsync<int>(sql, team);
    }

    public async Task Update(Team team)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            UPDATE Team 
            SET Name = @Name,
                Club_Id = @ClubId
            WHERE team_id = @TeamId
        """;
        await connection.ExecuteAsync(sql, team);
    }

    public async Task Delete(int id)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            DELETE FROM Team 
            WHERE team_id = @id
        """;
        await connection.ExecuteAsync(sql, new { id });
    }

    public async Task DeleteAll()
    {
        using var connection = _context.CreateConnection();
        var sql = """
            DELETE FROM Team
        """;
        await connection.ExecuteAsync(sql);
    }
}
