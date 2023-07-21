-- Create the CricketMatch table
CREATE TABLE CricketMatch (
    match_id INT PRIMARY KEY AUTO_INCREMENT,
    venue VARCHAR(100),
    date DATE,
    result VARCHAR(200)
);

-- Create the Team table
CREATE TABLE Team (
    team_id INT PRIMARY KEY AUTO_INCREMENT,
    name VARCHAR(100)
    -- Add any other columns you may need for the team information
);

-- Create the Player table
CREATE TABLE Player (
    player_id INT PRIMARY KEY AUTO_INCREMENT,
    name VARCHAR(100)
    -- Add any other columns you may need for player information
);

-- Create the SelectdTeam table
CREATE TABLE TeamSelection (
    team_selection_id INT PRIMARY KEY AUTO_INCREMENT,
	player_id  INT,
	team_id INT,
	match_id INT, 
    role VARCHAR(20),
    FOREIGN KEY (player_id) REFERENCES Player (player_id),
	FOREIGN KEY (team_id) REFERENCES Team (team_id),
	FOREIGN KEY (match_id) REFERENCES CricketMatch (match_id)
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
