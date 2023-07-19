namespace WebApi.Repositories;

using Dapper;
using WebApi.Entities;
using WebApi.Helpers;

public interface IMatchRepository
{
    Task<IEnumerable<Match>> GetAll();
    Task<Match> GetById(int id);
    Task Create(Match team);
    Task Update(Match team);
    Task Delete(int id);
    Task DeleteAll();
}

public class MatchRepository : IMatchRepository
{
    private DataContext _context;

    public MatchRepository(DataContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<Match>> GetAll()
    {
        using var connection = _context.CreateConnection();
        var sql = """
            SELECT * FROM CricketMatch
        """;
        return await connection.QueryAsync<Match>(sql);
    }

    public async Task<Match> GetById(int id)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            SELECT * FROM CricketMatch 
            WHERE match_id = @id
        """;
        return await connection.QuerySingleOrDefaultAsync<Match>(sql, new { id });
    }

    public async Task Create(Match team)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            INSERT INTO CricketMatch (Venue, Date)
            VALUES (@Venue, @Date)
        """;
        await connection.ExecuteAsync(sql, team);
    }

    public async Task Update(Match team)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            UPDATE CricketMatch 
            SET Venue = @Venue,
            Date = @Date,
            Result = @Result
            WHERE match_id = @Id
        """;
        await connection.ExecuteAsync(sql, team);
    }

    public async Task Delete(int id)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            DELETE FROM CricketMatch 
            WHERE match_id = @id
        """;
        await connection.ExecuteAsync(sql, new { id });
    }

    public async Task DeleteAll()
    {
        using var connection = _context.CreateConnection();
        var sql = """
            DELETE FROM CricketMatch
        """;
        await connection.ExecuteAsync(sql);
    }
}