-- The password last taken from configuration, so it is applied once and not at every start.
ALTER TABLE AppUser
    ADD COLUMN IF NOT EXISTS configured_password_hash VARCHAR(255);
