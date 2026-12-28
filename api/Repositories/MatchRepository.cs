namespace WebApi.Repositories;

using Dapper;
using System.Net.NetworkInformation;
using WebApi.Entities;
using WebApi.Helpers;

public interface IMatchRepository
{
    /// <summary>All matches, without their Cricsheet documents, which are large.</summary>
    Task<IEnumerable<Match>> GetAll();
    /// <summary>Changes whenever anything that player statistics are built from changes.</summary>
    Task<string> GetStatisticsVersion();
    Task<Match> GetById(int id);
    Task<int> Create(Match match);
    Task Update(Match match);
    /// <summary>Also replaces the pause reason, so any change of status clears it.</summary>
    Task UpdateStatus(int id, string status, string? result, string? pauseReason = null);
    Task<IEnumerable<MatchTeamSelection>> GetSelections(int matchId);
    Task<IEnumerable<MatchInnings>> GetInnings(int matchId);
    Task<IEnumerable<BallDelivery>> GetDeliveries(int inningsId);
    /// <summary>Returns null, and adds nothing, if the match already has an innings with this number.</summary>
    Task<int?> CreateInnings(MatchInnings innings);
    Task UpdateInnings(MatchInnings innings);
    /// <summary>Returns null, and adds nothing, if the request was already recorded in the innings.</summary>
    Task<int?> AddDelivery(BallDelivery delivery);
    /// <summary>Returns false if the delivery was already gone.</summary>
    Task<bool> DeleteDelivery(int ballId);
    Task ReplaceSelections(int matchId, IEnumerable<MatchTeamSelection> selections);
    Task UpdateCricsheetJson(int id, string? json);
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
                pause_reason as PauseReason,
                match_rules_json as MatchRulesJson
            FROM CricketMatch;
        """;
        return await connection.QueryAsync<Match>(sql);
    }

    public async Task<string> GetStatisticsVersion()
    {
        using var connection = _context.CreateConnection();
        // PostgreSQL gives a row a new xmin each time it is written. Deliveries are left out
        // because scoring or undoing one always updates its innings too.
        var sql = """
            WITH completed AS (
                SELECT match_id, xmin FROM CricketMatch WHERE lower(status) = 'completed'
            )
            SELECT md5(format('%s|%s|%s|%s|%s|%s',
                (SELECT string_agg(match_id || ':' || xmin, ',' ORDER BY match_id) FROM completed),
                (SELECT string_agg(i.innings_id || ':' || i.xmin, ',' ORDER BY i.innings_id)
                    FROM Innings i INNER JOIN completed USING (match_id)),
                (SELECT string_agg(ts.team_selection_id || ':' || ts.xmin, ',' ORDER BY ts.team_selection_id)
                    FROM TeamSelection ts INNER JOIN completed USING (match_id)),
                (SELECT string_agg(player_id || ':' || xmin, ',' ORDER BY player_id) FROM Player),
                (SELECT string_agg(team_id || ':' || xmin, ',' ORDER BY team_id) FROM Team),
                (SELECT string_agg(club_id || ':' || xmin, ',' ORDER BY club_id) FROM Club)))
        """;
        return (await connection.ExecuteScalarAsync<string>(sql))!;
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
                pause_reason as PauseReason,
                cricsheet_json as CricsheetJson,
                match_rules_json as MatchRulesJson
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
                Cricsheet_Json,
                Match_Rules_Json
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
                @CricsheetJson,
                @MatchRulesJson
            )
            RETURNING match_id;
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
            Cricsheet_Json = @CricsheetJson,
            Match_Rules_Json = @MatchRulesJson
            WHERE match_id = @MatchId
        """;
        await connection.ExecuteAsync(sql, match);
    }

    public async Task UpdateStatus(int id, string status, string? result, string? pauseReason = null)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            UPDATE CricketMatch
            SET Status = @status,
                Result = @result,
                Pause_Reason = @pauseReason
            WHERE match_id = @id
        """;
        await connection.ExecuteAsync(sql, new { id, status, result, pauseReason });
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
            ORDER BY ts.team_id, ts.team_selection_id
        """;
        return await connection.QueryAsync<MatchTeamSelection>(sql, new { matchId });
    }

    public async Task<IEnumerable<MatchInnings>> GetInnings(int matchId)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            SELECT
                innings_id as InningsId,
                match_id as MatchId,
                innings_number as InningsNumber,
                batting_team_id as BattingTeamId,
                bowling_team_id as BowlingTeamId,
                runs as Runs,
                wickets as Wickets,
                overs as Overs,
                extras as Extras,
                opening_striker_player_id as OpeningStrikerPlayerId,
                opening_non_striker_player_id as OpeningNonStrikerPlayerId,
                striker_player_id as StrikerPlayerId,
                non_striker_player_id as NonStrikerPlayerId,
                batting_order_json as BattingOrderJson,
                is_complete as IsComplete
            FROM Innings
            WHERE match_id = @matchId
            ORDER BY innings_number, innings_id
        """;
        return await connection.QueryAsync<MatchInnings>(sql, new { matchId });
    }

    public async Task<IEnumerable<BallDelivery>> GetDeliveries(int inningsId)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            SELECT
                ball_id as BallId,
                innings_id as InningsId,
                over_number as OverNumber,
                ball_number as BallNumber,
                batsman_id as BatsmanId,
                bowler_id as BowlerId,
                runs_scored as RunsScored,
                extras as Extras,
                extra_runs as ExtraRuns,
                is_legal_delivery as IsLegalDelivery,
                dismissal_type as DismissalType,
                dismissed_batsman_id as DismissedBatsmanId,
                incoming_batter_id as IncomingBatterId,
                fielder_id as FielderId,
                second_fielder_id as SecondFielderId,
                other_details as OtherDetails,
                request_id as RequestId
            FROM BallByBall
            WHERE innings_id = @inningsId
            ORDER BY ball_id
        """;
        return await connection.QueryAsync<BallDelivery>(sql, new { inningsId });
    }

    public async Task<int?> CreateInnings(MatchInnings innings)
    {
        using var connection = _context.CreateConnection();
        connection.Open();
        using var transaction = connection.BeginTransaction();

        // Makes a second request to start the innings wait, and then see that it exists.
        await connection.ExecuteAsync(
            "SELECT match_id FROM CricketMatch WHERE match_id = @MatchId FOR UPDATE", innings, transaction);

        var sql = """
            INSERT INTO Innings (
                match_id,
                innings_number,
                batting_team_id,
                bowling_team_id,
                runs,
                wickets,
                overs,
                extras,
                opening_striker_player_id,
                opening_non_striker_player_id,
                striker_player_id,
                non_striker_player_id,
                batting_order_json,
                is_complete
            )
            SELECT
                @MatchId,
                @InningsNumber,
                @BattingTeamId,
                @BowlingTeamId,
                @Runs,
                @Wickets,
                @Overs,
                @Extras,
                @OpeningStrikerPlayerId,
                @OpeningNonStrikerPlayerId,
                @StrikerPlayerId,
                @NonStrikerPlayerId,
                @BattingOrderJson,
                @IsComplete
            WHERE NOT EXISTS (
                SELECT 1 FROM Innings WHERE match_id = @MatchId AND innings_number = @InningsNumber
            )
            RETURNING innings_id
        """;
        var inningsId = await connection.ExecuteScalarAsync<int?>(sql, innings, transaction);
        transaction.Commit();
        return inningsId;
    }

    public async Task UpdateInnings(MatchInnings innings)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            UPDATE Innings
            SET runs = @Runs,
                wickets = @Wickets,
                overs = @Overs,
                extras = @Extras,
                opening_striker_player_id = @OpeningStrikerPlayerId,
                opening_non_striker_player_id = @OpeningNonStrikerPlayerId,
                striker_player_id = @StrikerPlayerId,
                non_striker_player_id = @NonStrikerPlayerId,
                batting_order_json = @BattingOrderJson,
                is_complete = @IsComplete
            WHERE innings_id = @InningsId
        """;
        await connection.ExecuteAsync(sql, innings);
    }

    public async Task<int?> AddDelivery(BallDelivery delivery)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            INSERT INTO BallByBall (
                innings_id,
                over_number,
                ball_number,
                batsman_id,
                bowler_id,
                runs_scored,
                extras,
                extra_runs,
                is_legal_delivery,
                dismissal_type,
                dismissed_batsman_id,
                incoming_batter_id,
                fielder_id,
                second_fielder_id,
                other_details,
                request_id
            )
            VALUES (
                @InningsId,
                @OverNumber,
                @BallNumber,
                @BatsmanId,
                @BowlerId,
                @RunsScored,
                @Extras,
                @ExtraRuns,
                @IsLegalDelivery,
                @DismissalType,
                @DismissedBatsmanId,
                @IncomingBatterId,
                @FielderId,
                @SecondFielderId,
                @OtherDetails,
                @RequestId
            )
            ON CONFLICT DO NOTHING
            RETURNING ball_id
        """;
        return await connection.ExecuteScalarAsync<int?>(sql, delivery);
    }

    public async Task<bool> DeleteDelivery(int ballId)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            DELETE FROM BallByBall
            WHERE ball_id = @ballId
        """;
        return await connection.ExecuteAsync(sql, new { ballId }) > 0;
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

    public async Task UpdateCricsheetJson(int id, string? json)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            UPDATE CricketMatch
            SET Cricsheet_Json = @json
            WHERE match_id = @id
        """;
        await connection.ExecuteAsync(sql, new { id, json });
    }

    public async Task Delete(int id)
    {
        using var connection = _context.CreateConnection();
        var sql = """
            DELETE FROM FallOfWicket
            WHERE innings_id IN (SELECT innings_id FROM Innings WHERE match_id = @id);

            DELETE FROM BattingScorecard
            WHERE innings_id IN (SELECT innings_id FROM Innings WHERE match_id = @id);

            DELETE FROM BowlingScorecard
            WHERE innings_id IN (SELECT innings_id FROM Innings WHERE match_id = @id);

            DELETE FROM BallByBall
            WHERE innings_id IN (SELECT innings_id FROM Innings WHERE match_id = @id);

            DELETE FROM Innings
            WHERE match_id = @id;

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
            DELETE FROM FallOfWicket;

            DELETE FROM BattingScorecard;

            DELETE FROM BowlingScorecard;

            DELETE FROM BallByBall;

            DELETE FROM Innings;

            DELETE FROM TeamSelection;

            DELETE FROM CricketMatch
        """;
        await connection.ExecuteAsync(sql);
    }
}
