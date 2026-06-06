ALTER TABLE CricketMatch
    ADD COLUMN IF NOT EXISTS match_rules_json TEXT;
