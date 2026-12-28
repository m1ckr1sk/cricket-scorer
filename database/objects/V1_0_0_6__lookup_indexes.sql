-- Loading one match. TeamSelection already has an index that starts with match_id.
CREATE INDEX IF NOT EXISTS idx_innings_match ON Innings (match_id);
CREATE INDEX IF NOT EXISTS idx_ball_by_ball_innings ON BallByBall (innings_id, ball_id);

-- Finding what belongs to a club or team, including when one is deleted.
CREATE INDEX IF NOT EXISTS idx_team_club ON Team (club_id);
CREATE INDEX IF NOT EXISTS idx_player_club ON Player (club_id);
CREATE INDEX IF NOT EXISTS idx_team_selection_team ON TeamSelection (team_id);
CREATE INDEX IF NOT EXISTS idx_team_selection_player ON TeamSelection (player_id);
CREATE INDEX IF NOT EXISTS idx_cricket_match_home_team ON CricketMatch (home_team_id);
CREATE INDEX IF NOT EXISTS idx_cricket_match_away_team ON CricketMatch (away_team_id);
