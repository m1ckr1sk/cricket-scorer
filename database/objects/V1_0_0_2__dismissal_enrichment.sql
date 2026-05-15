ALTER TABLE BallByBall
    ADD COLUMN IF NOT EXISTS second_fielder_id INT REFERENCES Player(player_id);
