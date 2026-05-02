-- WARNING:
-- This script resets the application tables and inserts a predictable set of
-- user acceptance testing data for the current match setup MVP.

SET FOREIGN_KEY_CHECKS = 0;
TRUNCATE TABLE BallByBall;
TRUNCATE TABLE BattingScorecard;
TRUNCATE TABLE BowlingScorecard;
TRUNCATE TABLE FallOfWicket;
TRUNCATE TABLE Innings;
TRUNCATE TABLE TeamSelection;
TRUNCATE TABLE CricketMatch;
TRUNCATE TABLE Team;
TRUNCATE TABLE Player;
SET FOREIGN_KEY_CHECKS = 1;

INSERT INTO Team (name) VALUES
    ('Northern Knights'),
    ('Coastal Chargers'),
    ('Valley Strikers'),
    ('City Blaze');

SET @northern_knights_id = 1;
SET @coastal_chargers_id = 2;
SET @valley_strikers_id = 3;
SET @city_blaze_id = 4;

INSERT INTO Player (name) VALUES
    ('Aiden Clarke'),
    ('Ben Holloway'),
    ('Callum Reid'),
    ('Declan Marsh'),
    ('Ethan Foster'),
    ('Finley Rhodes'),
    ('George Conway'),
    ('Harry Steele'),
    ('Isaac Doyle'),
    ('Jack Mercer'),
    ('Lewis Grant'),
    ('Mason Turner'),
    ('Noah Watts'),
    ('Oliver Kent'),
    ('Parker Lane'),
    ('Quinn Doyle'),
    ('Riley Shaw'),
    ('Samir Khan'),
    ('Toby Cole'),
    ('Umar Rashid'),
    ('Vikram Sethi'),
    ('Will Hart'),
    ('Xavier Moss'),
    ('Yash Patel'),
    ('Zane Fletcher'),
    ('Arlo Bennett'),
    ('Blake Howard'),
    ('Corey Payne'),
    ('Dylan Briggs'),
    ('Eli Sutton'),
    ('Flynn Carson'),
    ('Gabe Austin'),
    ('Hudson Price'),
    ('Ibrahim Ali'),
    ('Joel Pritchard'),
    ('Kian Walsh'),
    ('Logan Woods'),
    ('Micah Perry'),
    ('Nate Rowe'),
    ('Owen Saunders'),
    ('Prem Nair'),
    ('Rohan Das'),
    ('Sahil Mehta'),
    ('Theo Barrett');

SET @nk_1 = 1;
SET @cc_1 = 12;
SET @vs_1 = 23;
SET @cb_1 = 34;

INSERT INTO CricketMatch (
    name,
    match_type,
    overs_per_innings,
    venue,
    date,
    start_time,
    home_team_id,
    away_team_id,
    toss_winner_team_id,
    toss_decision,
    status,
    result
) VALUES
    (
        'Summer Series Opener',
        'T20',
        20,
        'Lords',
        '2026-06-14',
        '2026-06-14 10:30:00',
        @northern_knights_id,
        @coastal_chargers_id,
        @northern_knights_id,
        'Bat',
        'ReadyToStart',
        NULL
    ),
    (
        'Harbour Lights Invitational',
        'ODI',
        50,
        'The Oval',
        '2026-06-21',
        '2026-06-21 11:00:00',
        @valley_strikers_id,
        @city_blaze_id,
        NULL,
        NULL,
        'TeamsReady',
        NULL
    ),
    (
        'Community Shield Warmup',
        'T20',
        20,
        'Old Trafford',
        '2026-06-28',
        '2026-06-28 18:00:00',
        @northern_knights_id,
        @city_blaze_id,
        NULL,
        NULL,
        'Draft',
        NULL
    ),
    (
        'Archive Demo Match',
        'T20',
        20,
        'Edgbaston',
        '2026-05-01',
        '2026-05-01 14:00:00',
        @northern_knights_id,
        @coastal_chargers_id,
        @coastal_chargers_id,
        'Bowl',
        'Completed',
        'Northern Knights won by 16 runs'
    );

SET @match_ready_id = 1;
SET @match_teams_ready_id = 2;
SET @match_draft_id = 3;
SET @match_archive_id = 4;

INSERT INTO TeamSelection (player_id, team_id, match_id, is_playing_xi, is_captain, is_wicket_keeper) VALUES
    (@nk_1 + 0, @northern_knights_id, @match_ready_id, TRUE, TRUE, FALSE),
    (@nk_1 + 1, @northern_knights_id, @match_ready_id, TRUE, FALSE, TRUE),
    (@nk_1 + 2, @northern_knights_id, @match_ready_id, TRUE, FALSE, FALSE),
    (@nk_1 + 3, @northern_knights_id, @match_ready_id, TRUE, FALSE, FALSE),
    (@nk_1 + 4, @northern_knights_id, @match_ready_id, TRUE, FALSE, FALSE),
    (@nk_1 + 5, @northern_knights_id, @match_ready_id, TRUE, FALSE, FALSE),
    (@nk_1 + 6, @northern_knights_id, @match_ready_id, TRUE, FALSE, FALSE),
    (@nk_1 + 7, @northern_knights_id, @match_ready_id, TRUE, FALSE, FALSE),
    (@nk_1 + 8, @northern_knights_id, @match_ready_id, TRUE, FALSE, FALSE),
    (@nk_1 + 9, @northern_knights_id, @match_ready_id, TRUE, FALSE, FALSE),
    (@nk_1 + 10, @northern_knights_id, @match_ready_id, TRUE, FALSE, FALSE),
    (@cc_1 + 0, @coastal_chargers_id, @match_ready_id, TRUE, TRUE, FALSE),
    (@cc_1 + 1, @coastal_chargers_id, @match_ready_id, TRUE, FALSE, TRUE),
    (@cc_1 + 2, @coastal_chargers_id, @match_ready_id, TRUE, FALSE, FALSE),
    (@cc_1 + 3, @coastal_chargers_id, @match_ready_id, TRUE, FALSE, FALSE),
    (@cc_1 + 4, @coastal_chargers_id, @match_ready_id, TRUE, FALSE, FALSE),
    (@cc_1 + 5, @coastal_chargers_id, @match_ready_id, TRUE, FALSE, FALSE),
    (@cc_1 + 6, @coastal_chargers_id, @match_ready_id, TRUE, FALSE, FALSE),
    (@cc_1 + 7, @coastal_chargers_id, @match_ready_id, TRUE, FALSE, FALSE),
    (@cc_1 + 8, @coastal_chargers_id, @match_ready_id, TRUE, FALSE, FALSE),
    (@cc_1 + 9, @coastal_chargers_id, @match_ready_id, TRUE, FALSE, FALSE),
    (@cc_1 + 10, @coastal_chargers_id, @match_ready_id, TRUE, FALSE, FALSE),
    (@vs_1 + 0, @valley_strikers_id, @match_teams_ready_id, TRUE, TRUE, FALSE),
    (@vs_1 + 1, @valley_strikers_id, @match_teams_ready_id, TRUE, FALSE, TRUE),
    (@vs_1 + 2, @valley_strikers_id, @match_teams_ready_id, TRUE, FALSE, FALSE),
    (@vs_1 + 3, @valley_strikers_id, @match_teams_ready_id, TRUE, FALSE, FALSE),
    (@vs_1 + 4, @valley_strikers_id, @match_teams_ready_id, TRUE, FALSE, FALSE),
    (@vs_1 + 5, @valley_strikers_id, @match_teams_ready_id, TRUE, FALSE, FALSE),
    (@vs_1 + 6, @valley_strikers_id, @match_teams_ready_id, TRUE, FALSE, FALSE),
    (@vs_1 + 7, @valley_strikers_id, @match_teams_ready_id, TRUE, FALSE, FALSE),
    (@vs_1 + 8, @valley_strikers_id, @match_teams_ready_id, TRUE, FALSE, FALSE),
    (@vs_1 + 9, @valley_strikers_id, @match_teams_ready_id, TRUE, FALSE, FALSE),
    (@vs_1 + 10, @valley_strikers_id, @match_teams_ready_id, TRUE, FALSE, FALSE),
    (@cb_1 + 0, @city_blaze_id, @match_teams_ready_id, TRUE, TRUE, FALSE),
    (@cb_1 + 1, @city_blaze_id, @match_teams_ready_id, TRUE, FALSE, TRUE),
    (@cb_1 + 2, @city_blaze_id, @match_teams_ready_id, TRUE, FALSE, FALSE),
    (@cb_1 + 3, @city_blaze_id, @match_teams_ready_id, TRUE, FALSE, FALSE),
    (@cb_1 + 4, @city_blaze_id, @match_teams_ready_id, TRUE, FALSE, FALSE),
    (@cb_1 + 5, @city_blaze_id, @match_teams_ready_id, TRUE, FALSE, FALSE),
    (@cb_1 + 6, @city_blaze_id, @match_teams_ready_id, TRUE, FALSE, FALSE),
    (@cb_1 + 7, @city_blaze_id, @match_teams_ready_id, TRUE, FALSE, FALSE),
    (@cb_1 + 8, @city_blaze_id, @match_teams_ready_id, TRUE, FALSE, FALSE),
    (@cb_1 + 9, @city_blaze_id, @match_teams_ready_id, TRUE, FALSE, FALSE),
    (@cb_1 + 10, @city_blaze_id, @match_teams_ready_id, TRUE, FALSE, FALSE),
    (@nk_1 + 0, @northern_knights_id, @match_archive_id, TRUE, TRUE, FALSE),
    (@nk_1 + 1, @northern_knights_id, @match_archive_id, TRUE, FALSE, TRUE),
    (@nk_1 + 2, @northern_knights_id, @match_archive_id, TRUE, FALSE, FALSE),
    (@nk_1 + 3, @northern_knights_id, @match_archive_id, TRUE, FALSE, FALSE),
    (@nk_1 + 4, @northern_knights_id, @match_archive_id, TRUE, FALSE, FALSE),
    (@nk_1 + 5, @northern_knights_id, @match_archive_id, TRUE, FALSE, FALSE),
    (@nk_1 + 6, @northern_knights_id, @match_archive_id, TRUE, FALSE, FALSE),
    (@nk_1 + 7, @northern_knights_id, @match_archive_id, TRUE, FALSE, FALSE),
    (@nk_1 + 8, @northern_knights_id, @match_archive_id, TRUE, FALSE, FALSE),
    (@nk_1 + 9, @northern_knights_id, @match_archive_id, TRUE, FALSE, FALSE),
    (@nk_1 + 10, @northern_knights_id, @match_archive_id, TRUE, FALSE, FALSE),
    (@cc_1 + 0, @coastal_chargers_id, @match_archive_id, TRUE, TRUE, FALSE),
    (@cc_1 + 1, @coastal_chargers_id, @match_archive_id, TRUE, FALSE, TRUE),
    (@cc_1 + 2, @coastal_chargers_id, @match_archive_id, TRUE, FALSE, FALSE),
    (@cc_1 + 3, @coastal_chargers_id, @match_archive_id, TRUE, FALSE, FALSE),
    (@cc_1 + 4, @coastal_chargers_id, @match_archive_id, TRUE, FALSE, FALSE),
    (@cc_1 + 5, @coastal_chargers_id, @match_archive_id, TRUE, FALSE, FALSE),
    (@cc_1 + 6, @coastal_chargers_id, @match_archive_id, TRUE, FALSE, FALSE),
    (@cc_1 + 7, @coastal_chargers_id, @match_archive_id, TRUE, FALSE, FALSE),
    (@cc_1 + 8, @coastal_chargers_id, @match_archive_id, TRUE, FALSE, FALSE),
    (@cc_1 + 9, @coastal_chargers_id, @match_archive_id, TRUE, FALSE, FALSE),
    (@cc_1 + 10, @coastal_chargers_id, @match_archive_id, TRUE, FALSE, FALSE);

INSERT INTO Innings (match_id, batting_team_id, bowling_team_id, runs, wickets, overs, extras) VALUES
    (@match_archive_id, @northern_knights_id, @coastal_chargers_id, 168, 6, 20.00, 9),
    (@match_archive_id, @coastal_chargers_id, @northern_knights_id, 152, 9, 20.00, 7);

SET @archive_innings_1 = 1;
SET @archive_innings_2 = 2;

INSERT INTO BallByBall (
    innings_id,
    over_number,
    ball_number,
    batsman_id,
    bowler_id,
    runs_scored,
    extras,
    dismissal_type,
    dismissed_batsman_id,
    fielder_id,
    other_details
) VALUES
    (@archive_innings_1, 1, 1, @nk_1 + 0, @cc_1 + 8, 4, NULL, NULL, NULL, NULL, 'Driven through cover'),
    (@archive_innings_1, 4, 6, @nk_1 + 3, @cc_1 + 6, 0, NULL, 'Caught', @nk_1 + 3, @cc_1 + 4, 'Taken at deep mid-wicket'),
    (@archive_innings_1, 12, 2, @nk_1 + 5, @cc_1 + 9, 6, NULL, NULL, NULL, NULL, 'Pulled over square leg'),
    (@archive_innings_2, 2, 3, @cc_1 + 0, @nk_1 + 8, 1, 'Wide', NULL, NULL, NULL, 'Wayward line outside off'),
    (@archive_innings_2, 9, 5, @cc_1 + 2, @nk_1 + 7, 0, NULL, 'Bowled', @cc_1 + 2, NULL, 'Yorker on middle stump'),
    (@archive_innings_2, 18, 4, @cc_1 + 7, @nk_1 + 10, 2, NULL, NULL, NULL, NULL, 'Clipped behind square');

INSERT INTO BattingScorecard (
    innings_id,
    player_id,
    runs_scored,
    balls_faced,
    dismissal_type,
    dismissed_by_player_id,
    dismissal_details
) VALUES
    (@archive_innings_1, @nk_1 + 0, 54, 38, 'Caught', @cc_1 + 6, 'Caught by Vikram Sethi at long-on'),
    (@archive_innings_1, @nk_1 + 5, 41, 24, 'Not Out', NULL, NULL),
    (@archive_innings_2, @cc_1 + 0, 33, 27, 'Caught', @nk_1 + 8, 'Caught behind by Ben Holloway'),
    (@archive_innings_2, @cc_1 + 7, 29, 19, 'Not Out', NULL, NULL);

INSERT INTO BowlingScorecard (
    innings_id,
    player_id,
    overs_bowled,
    runs_conceded,
    wickets_taken
) VALUES
    (@archive_innings_1, @cc_1 + 6, 4.00, 28, 2),
    (@archive_innings_1, @cc_1 + 8, 4.00, 31, 1),
    (@archive_innings_2, @nk_1 + 7, 4.00, 24, 3),
    (@archive_innings_2, @nk_1 + 8, 4.00, 26, 2);

INSERT INTO FallOfWicket (
    innings_id,
    wicket_number,
    player_id,
    score_at_dismissal
) VALUES
    (@archive_innings_1, 1, @nk_1 + 3, 42),
    (@archive_innings_1, 2, @nk_1 + 6, 87),
    (@archive_innings_2, 1, @cc_1 + 2, 58),
    (@archive_innings_2, 2, @cc_1 + 5, 96);

SELECT 'UAT seed data loaded' AS message;
SELECT COUNT(*) AS team_count FROM Team;
SELECT COUNT(*) AS player_count FROM Player;
SELECT COUNT(*) AS match_count FROM CricketMatch;
