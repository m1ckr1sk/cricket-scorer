-- Identifies the request that recorded a delivery, so a repeat of it is not scored again.
ALTER TABLE BallByBall
    ADD COLUMN IF NOT EXISTS request_id UUID;

CREATE UNIQUE INDEX IF NOT EXISTS uq_ball_by_ball_request
    ON BallByBall (innings_id, request_id) WHERE request_id IS NOT NULL;
