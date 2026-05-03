ALTER TABLE Innings
    ADD COLUMN IF NOT EXISTS innings_number INT NOT NULL DEFAULT 1,
    ADD COLUMN IF NOT EXISTS opening_striker_player_id INT REFERENCES Player (player_id),
    ADD COLUMN IF NOT EXISTS opening_non_striker_player_id INT REFERENCES Player (player_id),
    ADD COLUMN IF NOT EXISTS striker_player_id INT REFERENCES Player (player_id),
    ADD COLUMN IF NOT EXISTS non_striker_player_id INT REFERENCES Player (player_id),
    ADD COLUMN IF NOT EXISTS batting_order_json TEXT,
    ADD COLUMN IF NOT EXISTS is_complete BOOLEAN NOT NULL DEFAULT FALSE;

ALTER TABLE BallByBall
    ADD COLUMN IF NOT EXISTS extra_runs INT NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS is_legal_delivery BOOLEAN NOT NULL DEFAULT TRUE,
    ADD COLUMN IF NOT EXISTS incoming_batter_id INT REFERENCES Player (player_id);
