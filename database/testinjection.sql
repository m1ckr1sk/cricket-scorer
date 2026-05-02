DELETE FROM Innings;
DELETE FROM TeamSelection;
DELETE FROM Team;
DELETE FROM CricketMatch;
DELETE FROM Player;

INSERT INTO Team(Name) VALUES ("Team1");
SET @team1id = LAST_INSERT_ID();

INSERT INTO Team(Name) VALUES ("Team2");
SET @team2id = LAST_INSERT_ID();

INSERT INTO CricketMatch(Venue) VALUE ("Lords");
SET @matchid = LAST_INSERT_ID();

INSERT INTO Player(Name) VALUE ("1");
SET @player1id = LAST_INSERT_ID();
INSERT INTO Player(Name) VALUE ("2");
SET @player2id = LAST_INSERT_ID();
INSERT INTO Player(Name) VALUE ("3");
INSERT INTO Player(Name) VALUE ("4");
INSERT INTO Player(Name) VALUE ("5");
INSERT INTO Player(Name) VALUE ("6");
INSERT INTO Player(Name) VALUE ("7");
INSERT INTO Player(Name) VALUE ("8");
INSERT INTO Player(Name) VALUE ("9");
INSERT INTO Player(Name) VALUE ("10");
INSERT INTO Player(Name) VALUE ("11");

INSERT INTO TeamSelection(Player_id, team_id, match_id, role) VALUE (@player1id, @team1id, @matchid, "Captain" );
  
Select * from TeamSelection;

INSERT INTO Innings(match_id, bowling_team_id, batting_team_id)
VALUE( @matchid, @team1id, @team2id);
SET @innings1id = LAST_INSERT_ID();

Select * from Innings;

SELECT * 
FROM Player 
INNER JOIN TeamSelection 
ON TeamSelection.player_id = Player.player_id
INNER JOIN Team 
ON Team.team_id = TeamSelection.team_id
where TeamSelection.match_id = @matchid;

insert into BallByBall(innings_id, over_number, ball_number, batsman_id, bowler_id, runs_scored)
VALUES(@innings1id, 1, 1,@player1id, @player2id, 2);

SELECT * FROm BallByBall;

-- where TeamSelection.match_id = @matchid
-- AND TeamSelection.team_id = @team1id;

