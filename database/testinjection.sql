-- WARNING:
-- This script resets the application tables and inserts a predictable set of
-- user acceptance testing data for the current club-based match setup MVP.

TRUNCATE TABLE BallByBall, BattingScorecard, BowlingScorecard, FallOfWicket, Innings, TeamSelection, CricketMatch, Team, Player, Club RESTART IDENTITY CASCADE;

\set north_county_club_id 1
\set coastal_district_club_id 2
\set northern_knights_id 1
\set valley_strikers_id 2
\set coastal_chargers_id 3
\set city_blaze_id 4
\set north_player_1 1
\set coastal_player_1 23
\set match_ready_id 1
\set match_teams_ready_id 2
\set match_draft_id 3
\set match_archive_id 4
\set archive_innings_1 1
\set archive_innings_2 2

INSERT INTO Club (name) VALUES
    ('North County Cricket Club'),
    ('Coastal District Cricket Club');

INSERT INTO Team (name, club_id) VALUES
    ('Northern Knights', :north_county_club_id),
    ('Valley Strikers', :north_county_club_id),
    ('Coastal Chargers', :coastal_district_club_id),
    ('City Blaze', :coastal_district_club_id);

INSERT INTO Player (name, club_id) VALUES
    ('Aiden Clarke', :north_county_club_id),
    ('Ben Holloway', :north_county_club_id),
    ('Callum Reid', :north_county_club_id),
    ('Declan Marsh', :north_county_club_id),
    ('Ethan Foster', :north_county_club_id),
    ('Finley Rhodes', :north_county_club_id),
    ('George Conway', :north_county_club_id),
    ('Harry Steele', :north_county_club_id),
    ('Isaac Doyle', :north_county_club_id),
    ('Jack Mercer', :north_county_club_id),
    ('Lewis Grant', :north_county_club_id),
    ('Mason Turner', :north_county_club_id),
    ('Noah Watts', :north_county_club_id),
    ('Oliver Kent', :north_county_club_id),
    ('Parker Lane', :north_county_club_id),
    ('Quinn Doyle', :north_county_club_id),
    ('Riley Shaw', :north_county_club_id),
    ('Samir Khan', :north_county_club_id),
    ('Toby Cole', :north_county_club_id),
    ('Umar Rashid', :north_county_club_id),
    ('Vikram Sethi', :north_county_club_id),
    ('Will Hart', :north_county_club_id),
    ('Xavier Moss', :coastal_district_club_id),
    ('Yash Patel', :coastal_district_club_id),
    ('Zane Fletcher', :coastal_district_club_id),
    ('Arlo Bennett', :coastal_district_club_id),
    ('Blake Howard', :coastal_district_club_id),
    ('Corey Payne', :coastal_district_club_id),
    ('Dylan Briggs', :coastal_district_club_id),
    ('Eli Sutton', :coastal_district_club_id),
    ('Flynn Carson', :coastal_district_club_id),
    ('Gabe Austin', :coastal_district_club_id),
    ('Hudson Price', :coastal_district_club_id),
    ('Ibrahim Ali', :coastal_district_club_id),
    ('Joel Pritchard', :coastal_district_club_id),
    ('Kian Walsh', :coastal_district_club_id),
    ('Logan Woods', :coastal_district_club_id),
    ('Micah Perry', :coastal_district_club_id),
    ('Nate Rowe', :coastal_district_club_id),
    ('Owen Saunders', :coastal_district_club_id),
    ('Prem Nair', :coastal_district_club_id),
    ('Rohan Das', :coastal_district_club_id),
    ('Sahil Mehta', :coastal_district_club_id),
    ('Theo Barrett', :coastal_district_club_id);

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
        :northern_knights_id,
        :coastal_chargers_id,
        :northern_knights_id,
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
        :valley_strikers_id,
        :city_blaze_id,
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
        :northern_knights_id,
        :valley_strikers_id,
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
        :northern_knights_id,
        :coastal_chargers_id,
        :coastal_chargers_id,
        'Bowl',
        'Completed',
        'Northern Knights won by 16 runs'
    );

INSERT INTO TeamSelection (player_id, team_id, match_id, is_playing_xi, is_captain, is_wicket_keeper) VALUES
    ((:north_player_1 + 0), :northern_knights_id, :match_ready_id, TRUE, TRUE, FALSE),
    ((:north_player_1 + 1), :northern_knights_id, :match_ready_id, TRUE, FALSE, TRUE),
    ((:north_player_1 + 2), :northern_knights_id, :match_ready_id, TRUE, FALSE, FALSE),
    ((:north_player_1 + 3), :northern_knights_id, :match_ready_id, TRUE, FALSE, FALSE),
    ((:north_player_1 + 4), :northern_knights_id, :match_ready_id, TRUE, FALSE, FALSE),
    ((:north_player_1 + 5), :northern_knights_id, :match_ready_id, TRUE, FALSE, FALSE),
    ((:north_player_1 + 6), :northern_knights_id, :match_ready_id, TRUE, FALSE, FALSE),
    ((:north_player_1 + 7), :northern_knights_id, :match_ready_id, TRUE, FALSE, FALSE),
    ((:north_player_1 + 8), :northern_knights_id, :match_ready_id, TRUE, FALSE, FALSE),
    ((:north_player_1 + 9), :northern_knights_id, :match_ready_id, TRUE, FALSE, FALSE),
    ((:north_player_1 + 10), :northern_knights_id, :match_ready_id, TRUE, FALSE, FALSE),
    ((:coastal_player_1 + 0), :coastal_chargers_id, :match_ready_id, TRUE, TRUE, FALSE),
    ((:coastal_player_1 + 1), :coastal_chargers_id, :match_ready_id, TRUE, FALSE, TRUE),
    ((:coastal_player_1 + 2), :coastal_chargers_id, :match_ready_id, TRUE, FALSE, FALSE),
    ((:coastal_player_1 + 3), :coastal_chargers_id, :match_ready_id, TRUE, FALSE, FALSE),
    ((:coastal_player_1 + 4), :coastal_chargers_id, :match_ready_id, TRUE, FALSE, FALSE),
    ((:coastal_player_1 + 5), :coastal_chargers_id, :match_ready_id, TRUE, FALSE, FALSE),
    ((:coastal_player_1 + 6), :coastal_chargers_id, :match_ready_id, TRUE, FALSE, FALSE),
    ((:coastal_player_1 + 7), :coastal_chargers_id, :match_ready_id, TRUE, FALSE, FALSE),
    ((:coastal_player_1 + 8), :coastal_chargers_id, :match_ready_id, TRUE, FALSE, FALSE),
    ((:coastal_player_1 + 9), :coastal_chargers_id, :match_ready_id, TRUE, FALSE, FALSE),
    ((:coastal_player_1 + 10), :coastal_chargers_id, :match_ready_id, TRUE, FALSE, FALSE),
    ((:north_player_1 + 0), :valley_strikers_id, :match_teams_ready_id, TRUE, TRUE, FALSE),
    ((:north_player_1 + 1), :valley_strikers_id, :match_teams_ready_id, TRUE, FALSE, TRUE),
    ((:north_player_1 + 2), :valley_strikers_id, :match_teams_ready_id, TRUE, FALSE, FALSE),
    ((:north_player_1 + 3), :valley_strikers_id, :match_teams_ready_id, TRUE, FALSE, FALSE),
    ((:north_player_1 + 4), :valley_strikers_id, :match_teams_ready_id, TRUE, FALSE, FALSE),
    ((:north_player_1 + 5), :valley_strikers_id, :match_teams_ready_id, TRUE, FALSE, FALSE),
    ((:north_player_1 + 6), :valley_strikers_id, :match_teams_ready_id, TRUE, FALSE, FALSE),
    ((:north_player_1 + 7), :valley_strikers_id, :match_teams_ready_id, TRUE, FALSE, FALSE),
    ((:north_player_1 + 8), :valley_strikers_id, :match_teams_ready_id, TRUE, FALSE, FALSE),
    ((:north_player_1 + 9), :valley_strikers_id, :match_teams_ready_id, TRUE, FALSE, FALSE),
    ((:north_player_1 + 10), :valley_strikers_id, :match_teams_ready_id, TRUE, FALSE, FALSE),
    ((:coastal_player_1 + 0), :city_blaze_id, :match_teams_ready_id, TRUE, TRUE, FALSE),
    ((:coastal_player_1 + 1), :city_blaze_id, :match_teams_ready_id, TRUE, FALSE, TRUE),
    ((:coastal_player_1 + 2), :city_blaze_id, :match_teams_ready_id, TRUE, FALSE, FALSE),
    ((:coastal_player_1 + 3), :city_blaze_id, :match_teams_ready_id, TRUE, FALSE, FALSE),
    ((:coastal_player_1 + 4), :city_blaze_id, :match_teams_ready_id, TRUE, FALSE, FALSE),
    ((:coastal_player_1 + 5), :city_blaze_id, :match_teams_ready_id, TRUE, FALSE, FALSE),
    ((:coastal_player_1 + 6), :city_blaze_id, :match_teams_ready_id, TRUE, FALSE, FALSE),
    ((:coastal_player_1 + 7), :city_blaze_id, :match_teams_ready_id, TRUE, FALSE, FALSE),
    ((:coastal_player_1 + 8), :city_blaze_id, :match_teams_ready_id, TRUE, FALSE, FALSE),
    ((:coastal_player_1 + 9), :city_blaze_id, :match_teams_ready_id, TRUE, FALSE, FALSE),
    ((:coastal_player_1 + 10), :city_blaze_id, :match_teams_ready_id, TRUE, FALSE, FALSE),
    ((:north_player_1 + 0), :northern_knights_id, :match_archive_id, TRUE, TRUE, FALSE),
    ((:north_player_1 + 1), :northern_knights_id, :match_archive_id, TRUE, FALSE, TRUE),
    ((:north_player_1 + 2), :northern_knights_id, :match_archive_id, TRUE, FALSE, FALSE),
    ((:north_player_1 + 3), :northern_knights_id, :match_archive_id, TRUE, FALSE, FALSE),
    ((:north_player_1 + 4), :northern_knights_id, :match_archive_id, TRUE, FALSE, FALSE),
    ((:north_player_1 + 5), :northern_knights_id, :match_archive_id, TRUE, FALSE, FALSE),
    ((:north_player_1 + 6), :northern_knights_id, :match_archive_id, TRUE, FALSE, FALSE),
    ((:north_player_1 + 7), :northern_knights_id, :match_archive_id, TRUE, FALSE, FALSE),
    ((:north_player_1 + 8), :northern_knights_id, :match_archive_id, TRUE, FALSE, FALSE),
    ((:north_player_1 + 9), :northern_knights_id, :match_archive_id, TRUE, FALSE, FALSE),
    ((:north_player_1 + 10), :northern_knights_id, :match_archive_id, TRUE, FALSE, FALSE),
    ((:coastal_player_1 + 0), :coastal_chargers_id, :match_archive_id, TRUE, TRUE, FALSE),
    ((:coastal_player_1 + 1), :coastal_chargers_id, :match_archive_id, TRUE, FALSE, TRUE),
    ((:coastal_player_1 + 2), :coastal_chargers_id, :match_archive_id, TRUE, FALSE, FALSE),
    ((:coastal_player_1 + 3), :coastal_chargers_id, :match_archive_id, TRUE, FALSE, FALSE),
    ((:coastal_player_1 + 4), :coastal_chargers_id, :match_archive_id, TRUE, FALSE, FALSE),
    ((:coastal_player_1 + 5), :coastal_chargers_id, :match_archive_id, TRUE, FALSE, FALSE),
    ((:coastal_player_1 + 6), :coastal_chargers_id, :match_archive_id, TRUE, FALSE, FALSE),
    ((:coastal_player_1 + 7), :coastal_chargers_id, :match_archive_id, TRUE, FALSE, FALSE),
    ((:coastal_player_1 + 8), :coastal_chargers_id, :match_archive_id, TRUE, FALSE, FALSE),
    ((:coastal_player_1 + 9), :coastal_chargers_id, :match_archive_id, TRUE, FALSE, FALSE),
    ((:coastal_player_1 + 10), :coastal_chargers_id, :match_archive_id, TRUE, FALSE, FALSE);

INSERT INTO Innings (match_id, innings_number, batting_team_id, bowling_team_id, runs, wickets, overs, extras, is_complete) VALUES
    (:match_archive_id, 1, :northern_knights_id, :coastal_chargers_id, 168, 6, 20.00, 9, TRUE),
    (:match_archive_id, 2, :coastal_chargers_id, :northern_knights_id, 152, 9, 20.00, 7, TRUE);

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
    (:archive_innings_1, 1, 1, (:north_player_1 + 0), (:coastal_player_1 + 8), 4, NULL, NULL, NULL, NULL, 'Driven through cover'),
    (:archive_innings_1, 4, 6, (:north_player_1 + 3), (:coastal_player_1 + 6), 0, NULL, 'Caught', (:north_player_1 + 3), (:coastal_player_1 + 4), 'Taken at deep mid-wicket'),
    (:archive_innings_1, 12, 2, (:north_player_1 + 5), (:coastal_player_1 + 9), 6, NULL, NULL, NULL, NULL, 'Pulled over square leg'),
    (:archive_innings_2, 2, 3, (:coastal_player_1 + 0), (:north_player_1 + 8), 1, 'Wide', NULL, NULL, NULL, 'Wayward line outside off'),
    (:archive_innings_2, 9, 5, (:coastal_player_1 + 2), (:north_player_1 + 7), 0, NULL, 'Bowled', (:coastal_player_1 + 2), NULL, 'Yorker on middle stump'),
    (:archive_innings_2, 18, 4, (:coastal_player_1 + 7), (:north_player_1 + 10), 2, NULL, NULL, NULL, NULL, 'Clipped behind square');

INSERT INTO BattingScorecard (
    innings_id,
    player_id,
    runs_scored,
    balls_faced,
    dismissal_type,
    dismissed_by_player_id,
    dismissal_details
) VALUES
    (:archive_innings_1, (:north_player_1 + 0), 54, 38, 'Caught', (:coastal_player_1 + 6), 'Caught by Eli Sutton at long-on'),
    (:archive_innings_1, (:north_player_1 + 5), 41, 24, 'Not Out', NULL, NULL),
    (:archive_innings_2, (:coastal_player_1 + 0), 33, 27, 'Caught', (:north_player_1 + 8), 'Caught behind by Isaac Doyle'),
    (:archive_innings_2, (:coastal_player_1 + 7), 29, 19, 'Not Out', NULL, NULL);

INSERT INTO BowlingScorecard (
    innings_id,
    player_id,
    overs_bowled,
    runs_conceded,
    wickets_taken
) VALUES
    (:archive_innings_1, (:coastal_player_1 + 6), 4.00, 28, 2),
    (:archive_innings_1, (:coastal_player_1 + 8), 4.00, 31, 1),
    (:archive_innings_2, (:north_player_1 + 7), 4.00, 24, 3),
    (:archive_innings_2, (:north_player_1 + 8), 4.00, 26, 2);

INSERT INTO FallOfWicket (
    innings_id,
    wicket_number,
    player_id,
    score_at_dismissal
) VALUES
    (:archive_innings_1, 1, (:north_player_1 + 3), 42),
    (:archive_innings_1, 2, (:north_player_1 + 6), 87),
    (:archive_innings_2, 1, (:coastal_player_1 + 2), 58),
    (:archive_innings_2, 2, (:coastal_player_1 + 5), 96);

SELECT 'UAT seed data loaded' AS message;
SELECT COUNT(*) AS club_count FROM Club;
SELECT COUNT(*) AS team_count FROM Team;
SELECT COUNT(*) AS player_count FROM Player;
SELECT COUNT(*) AS match_count FROM CricketMatch;
