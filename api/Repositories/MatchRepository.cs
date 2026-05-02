namespace WebApi.Repositories;

using Dapper;
using System.Net.NetworkInformation;
using WebApi.Entities;
using WebApi.Helpers;

public interface IMatchRepository
{
    Task<IEnumerable<Match>> GetAll();
    Task<Match> GetById(int id);
    Task<int> Create(Match match);
    Task Update(Match match);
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
            SELECT match_id as 'MatchId', venue as 'Venue', date as 'Date', result as 'Result' FROM CricketMatch;
        """;
        return await connection.QueryAsync<Match>(sql);
    }

    public async Task<Match> GetById(int id)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            SELECT match_id as 'MatchId', venue as 'Venue', date as 'Date', result as 'Result' FROM CricketMatch
            WHERE match_id = @id
        """;
        return await connection.QuerySingleOrDefaultAsync<Match>(sql, new { id });
    }

    public async Task<int> Create(Match match)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            INSERT INTO CricketMatch (Venue, Date)
                VALUES (@Venue, @Date);
            SELECT LAST_INSERT_ID();
        """;
        return await connection.ExecuteScalarAsync<int>(sql, match);
    }

    public async Task Update(Match match)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            UPDATE CricketMatch 
            SET Venue = @Venue,
            Date = @Date,
            Result = @Result
            WHERE match_id = @MatchId
        """;
        await connection.ExecuteAsync(sql, match);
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