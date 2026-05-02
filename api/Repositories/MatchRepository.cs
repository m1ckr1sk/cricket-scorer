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
    Task<IEnumerable<MatchTeamSelection>> GetSelections(int matchId);
    Task ReplaceSelections(int matchId, IEnumerable<MatchTeamSelection> selections);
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
            SELECT
                match_id as MatchId,
                name as Name,
                match_type as MatchType,
                overs_per_innings as OversPerInnings,
                venue as Venue,
                date as Date,
                start_time as StartTime,
                home_team_id as HomeTeamId,
                away_team_id as AwayTeamId,
                toss_winner_team_id as TossWinnerTeamId,
                toss_decision as TossDecision,
                status as Status,
                result as Result,
                cricsheet_json as CricsheetJson
            FROM CricketMatch;
        """;
        return await connection.QueryAsync<Match>(sql);
    }

    public async Task<Match> GetById(int id)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            SELECT
                match_id as MatchId,
                name as Name,
                match_type as MatchType,
                overs_per_innings as OversPerInnings,
                venue as Venue,
                date as Date,
                start_time as StartTime,
                home_team_id as HomeTeamId,
                away_team_id as AwayTeamId,
                toss_winner_team_id as TossWinnerTeamId,
                toss_decision as TossDecision,
                status as Status,
                result as Result,
                cricsheet_json as CricsheetJson
            FROM CricketMatch
            WHERE match_id = @id
        """;
        return await connection.QuerySingleOrDefaultAsync<Match>(sql, new { id });
    }

    public async Task<int> Create(Match match)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            INSERT INTO CricketMatch (
                Name,
                Match_Type,
                Overs_Per_Innings,
                Venue,
                Date,
                Start_Time,
                Home_Team_Id,
                Away_Team_Id,
                Toss_Winner_Team_Id,
                Toss_Decision,
                Status,
                Result,
                Cricsheet_Json
            )
            VALUES (
                @Name,
                @MatchType,
                @OversPerInnings,
                @Venue,
                @Date,
                @StartTime,
                @HomeTeamId,
                @AwayTeamId,
                @TossWinnerTeamId,
                @TossDecision,
                @Status,
                @Result,
                @CricsheetJson
            );
            SELECT LAST_INSERT_ID();
        """;
        return await connection.ExecuteScalarAsync<int>(sql, match);
    }

    public async Task Update(Match match)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            UPDATE CricketMatch 
            SET Name = @Name,
            Match_Type = @MatchType,
            Overs_Per_Innings = @OversPerInnings,
            Venue = @Venue,
            Date = @Date,
            Start_Time = @StartTime,
            Home_Team_Id = @HomeTeamId,
            Away_Team_Id = @AwayTeamId,
            Toss_Winner_Team_Id = @TossWinnerTeamId,
            Toss_Decision = @TossDecision,
            Status = @Status,
            Result = @Result,
            Cricsheet_Json = @CricsheetJson
            WHERE match_id = @MatchId
        """;
        await connection.ExecuteAsync(sql, match);
    }

    public async Task<IEnumerable<MatchTeamSelection>> GetSelections(int matchId)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            SELECT
                ts.team_selection_id as TeamSelectionId,
                ts.match_id as MatchId,
                ts.team_id as TeamId,
                ts.player_id as PlayerId,
                p.name as PlayerName,
                ts.is_playing_xi as IsPlayingXi,
                ts.is_captain as IsCaptain,
                ts.is_wicket_keeper as IsWicketKeeper
            FROM TeamSelection ts
            INNER JOIN Player p ON p.player_id = ts.player_id
            WHERE ts.match_id = @matchId
            ORDER BY ts.team_id, p.name
        """;
        return await connection.QueryAsync<MatchTeamSelection>(sql, new { matchId });
    }

    public async Task ReplaceSelections(int matchId, IEnumerable<MatchTeamSelection> selections)
    {
        using var connection = _context.CreateConnection();
        connection.Open();
        using var transaction = connection.BeginTransaction();

        var deleteSql = """
            DELETE FROM TeamSelection
            WHERE match_id = @matchId
        """;

        await connection.ExecuteAsync(deleteSql, new { matchId }, transaction);

        var insertSql = """
            INSERT INTO TeamSelection (
                match_id,
                team_id,
                player_id,
                is_playing_xi,
                is_captain,
                is_wicket_keeper
            )
            VALUES (
                @MatchId,
                @TeamId,
                @PlayerId,
                @IsPlayingXi,
                @IsCaptain,
                @IsWicketKeeper
            )
        """;

        if (selections.Any())
        {
            await connection.ExecuteAsync(insertSql, selections, transaction);
        }

        transaction.Commit();
    }

    public async Task Delete(int id)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            DELETE FROM TeamSelection
            WHERE match_id = @id;

            DELETE FROM CricketMatch 
            WHERE match_id = @id
        """;
        await connection.ExecuteAsync(sql, new { id });
    }

    public async Task DeleteAll()
    {
        using var connection = _context.CreateConnection();
        var sql = """
            DELETE FROM TeamSelection;

            DELETE FROM CricketMatch
        """;
        await connection.ExecuteAsync(sql);
    }
}
