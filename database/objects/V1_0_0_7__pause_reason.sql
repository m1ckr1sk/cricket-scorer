-- Why a match is paused. This used to be kept in the result.
ALTER TABLE CricketMatch
    ADD COLUMN IF NOT EXISTS pause_reason VARCHAR(200);

UPDATE CricketMatch
SET pause_reason = substring(result FROM length('Paused: ') + 1),
    result = NULL
WHERE status = 'Paused' AND result LIKE 'Paused: %';

UPDATE CricketMatch
SET result = NULL
WHERE status <> 'Completed' AND result LIKE 'Resumed: %';
