namespace WebApi.Repositories;

using Dapper;
using WebApi.Entities;
using WebApi.Helpers;

public interface IPlayerRepository
{
    Task<IEnumerable<Player>> GetAll();
    Task<Player> GetById(int id);
    Task<Dictionary<int, Player>> GetByIds(IEnumerable<int> ids);
    Task<Dictionary<string, int>> GetPlayerIdsByExternalIdentity(string provider, IEnumerable<string> externalIds);
    Task UpsertExternalIdentityMappings(string provider, IDictionary<string, int> mappings);
    Task<int> Create(Player team);
    Task<IReadOnlyList<int>> CreateMany(int clubId, string[] names);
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

    public async Task<Dictionary<int, Player>> GetByIds(IEnumerable<int> ids)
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
            WHERE p.player_id = ANY(@ids)
        """;
        return (await connection.QueryAsync<Player>(sql, new { ids = ids.ToArray() })).ToDictionary(player => player.PlayerId);
    }

    public async Task<Dictionary<string, int>> GetPlayerIdsByExternalIdentity(string provider, IEnumerable<string> externalIds)
    {
        using var connection = _context.CreateConnection();
        var ids = externalIds
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        if (ids.Length == 0)
            return new Dictionary<string, int>(StringComparer.Ordinal);

        var sql = """
            SELECT
                external_id as ExternalId,
                player_id as PlayerId
            FROM PlayerExternalIdentity
            WHERE provider = @provider AND external_id = ANY(@ids)
        """;

        var rows = await connection.QueryAsync<(string ExternalId, int PlayerId)>(sql, new { provider, ids });
        return rows.ToDictionary(row => row.ExternalId, row => row.PlayerId, StringComparer.Ordinal);
    }

    public async Task UpsertExternalIdentityMappings(string provider, IDictionary<string, int> mappings)
    {
        var rows = mappings
            .Where(entry => !string.IsNullOrWhiteSpace(entry.Key))
            .Select(entry => new
            {
                Provider = provider,
                ExternalId = entry.Key,
                PlayerId = entry.Value
            })
            .ToArray();

        if (rows.Length == 0)
            return;

        using var connection = _context.CreateConnection();
        var sql = """
            INSERT INTO PlayerExternalIdentity (provider, external_id, player_id)
            VALUES (@Provider, @ExternalId, @PlayerId)
            ON CONFLICT (provider, external_id)
            DO UPDATE SET player_id = EXCLUDED.player_id
        """;

        await connection.ExecuteAsync(sql, rows);
    }

    public async Task<int> Create(Player team)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            INSERT INTO Player (Name, Club_Id)
            VALUES (@Name, @ClubId)
            RETURNING player_id;
        """;
        return await connection.ExecuteScalarAsync<int>(sql, team);
    }

    public async Task<IReadOnlyList<int>> CreateMany(int clubId, string[] names)
    {
        using var connection = _context.CreateConnection();
        // One statement, so a failure adds nobody.
        var sql = """
            INSERT INTO Player (Name, Club_Id)
            SELECT name, @clubId
            FROM unnest(@names) AS name
            RETURNING player_id;
        """;
        return (await connection.QueryAsync<int>(sql, new { clubId, names })).AsList();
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
