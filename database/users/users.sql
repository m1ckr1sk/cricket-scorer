DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'scoreradmin') THEN
        CREATE ROLE scoreradmin LOGIN PASSWORD 'scoreradmin';
    ELSE
        ALTER ROLE scoreradmin WITH LOGIN PASSWORD 'scoreradmin';
    END IF;
END $$;
