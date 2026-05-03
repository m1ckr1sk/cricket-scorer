-- Create the Club table
CREATE TABLE Club (
    club_id INT PRIMARY KEY AUTO_INCREMENT,
    name VARCHAR(100) NOT NULL
);

-- Create the CricketMatch table
CREATE TABLE CricketMatch (
    match_id INT PRIMARY KEY AUTO_INCREMENT,
    name VARCHAR(100),
    match_type VARCHAR(20),
    overs_per_innings INT,
    venue VARCHAR(100),
    date DATE,
    start_time DATETIME,
    home_team_id INT,
    away_team_id INT,
    toss_winner_team_id INT,
    toss_decision VARCHAR(20),
    status VARCHAR(30) NOT NULL DEFAULT 'Draft',
    result VARCHAR(200),
    cricsheet_json LONGTEXT
);

-- Create the Team table
CREATE TABLE Team (
    team_id INT PRIMARY KEY AUTO_INCREMENT,
    name VARCHAR(100) NOT NULL,
    club_id INT NOT NULL
);

-- Create the Player table
CREATE TABLE Player (
    player_id INT PRIMARY KEY AUTO_INCREMENT,
    name VARCHAR(100) NOT NULL,
    club_id INT NOT NULL
);

-- Create the AppUser table
CREATE TABLE AppUser (
    user_id INT PRIMARY KEY AUTO_INCREMENT,
    username VARCHAR(50) NOT NULL UNIQUE,
    password_hash VARCHAR(255) NOT NULL,
    role VARCHAR(20) NOT NULL
);

ALTER TABLE CricketMatch
ADD CONSTRAINT fk_match_home_team FOREIGN KEY (home_team_id) REFERENCES Team (team_id),
ADD CONSTRAINT fk_match_away_team FOREIGN KEY (away_team_id) REFERENCES Team (team_id),
ADD CONSTRAINT fk_match_toss_winner_team FOREIGN KEY (toss_winner_team_id) REFERENCES Team (team_id);

ALTER TABLE Team
ADD CONSTRAINT fk_team_club FOREIGN KEY (club_id) REFERENCES Club (club_id);

ALTER TABLE Player
ADD CONSTRAINT fk_player_club FOREIGN KEY (club_id) REFERENCES Club (club_id);

-- Create the SelectdTeam table
CREATE TABLE TeamSelection (
    team_selection_id INT PRIMARY KEY AUTO_INCREMENT,
	player_id  INT NOT NULL,
	team_id INT NOT NULL,
	match_id INT NOT NULL,
    is_playing_xi BOOLEAN NOT NULL DEFAULT TRUE,
    is_captain BOOLEAN NOT NULL DEFAULT FALSE,
    is_wicket_keeper BOOLEAN NOT NULL DEFAULT FALSE,
    UNIQUE KEY uq_match_player (match_id, player_id),
    FOREIGN KEY (player_id) REFERENCES Player (player_id),
	FOREIGN KEY (team_id) REFERENCES Team (team_id),
	FOREIGN KEY (match_id) REFERENCES CricketMatch (match_id) ON DELETE CASCADE
);

-- Create the Innings table
CREATE TABLE Innings (
    innings_id INT PRIMARY KEY AUTO_INCREMENT,
    match_id INT,
    batting_team_id INT,
    bowling_team_id INT,
    runs INT,
    wickets INT,
    overs DECIMAL(4, 2),
    extras INT,
    FOREIGN KEY (match_id) REFERENCES CricketMatch (match_id),
    FOREIGN KEY (batting_team_id) REFERENCES Team (team_id),
    FOREIGN KEY (bowling_team_id) REFERENCES Team (team_id)
);

-- Create the BallByBall table
CREATE TABLE BallByBall (
    ball_id INT PRIMARY KEY AUTO_INCREMENT,
    innings_id INT,
    over_number INT,
    ball_number INT,
    batsman_id INT,
    bowler_id INT,
    runs_scored INT,
    extras VARCHAR(20),
    dismissal_type VARCHAR(50),
    dismissed_batsman_id INT,
    fielder_id INT,
    other_details VARCHAR(100),
    FOREIGN KEY (innings_id) REFERENCES Innings (innings_id),
    FOREIGN KEY (batsman_id) REFERENCES Player (player_id),
    FOREIGN KEY (bowler_id) REFERENCES Player (player_id),
    FOREIGN KEY (dismissed_batsman_id) REFERENCES Player (player_id),
    FOREIGN KEY (fielder_id) REFERENCES Player (player_id)
);

-- Create the BattingScorecard table
CREATE TABLE BattingScorecard (
    batting_scorecard_id INT PRIMARY KEY AUTO_INCREMENT,
    innings_id INT,
    player_id INT,
    runs_scored INT,
    balls_faced INT,
    dismissal_type VARCHAR(50),
    dismissed_by_player_id INT,
    dismissal_details VARCHAR(100),
    FOREIGN KEY (innings_id) REFERENCES Innings (innings_id),
    FOREIGN KEY (player_id) REFERENCES Player (player_id),
    FOREIGN KEY (dismissed_by_player_id) REFERENCES Player (player_id)
);

-- Create the BowlingScorecard table
CREATE TABLE BowlingScorecard (
    bowling_scorecard_id INT PRIMARY KEY AUTO_INCREMENT,
    innings_id INT,
    player_id INT,
    overs_bowled DECIMAL(4, 2),
    runs_conceded INT,
    wickets_taken INT,
    FOREIGN KEY (innings_id) REFERENCES Innings (innings_id),
    FOREIGN KEY (player_id) REFERENCES Player (player_id)
);

-- Create the FallOfWicket table
CREATE TABLE FallOfWicket (
    fall_of_wicket_id INT PRIMARY KEY AUTO_INCREMENT,
    innings_id INT,
    wicket_number INT,
    player_id INT,
    score_at_dismissal INT,
    FOREIGN KEY (innings_id) REFERENCES Innings (innings_id),
    FOREIGN KEY (player_id) REFERENCES Player (player_id)
);
