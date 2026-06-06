docker run --rm --network cricket-scorer_default -e PGHOST=db -e PGPORT=5432 -e PGDATABASE=cricket_score -e PGUSER=scoreradmin -e PGPASSWORD=scoreradmin  -e FLYWAY_URL="jdbc:postgresql://db:5432/cricket_score" -e FLYWAY_USER=scoreradmin  -e FLYWAY_PASSWORD=scoreradmin --entrypoint /flyway/migrate.sh cricket-flyway



docker compose exec db psql -U scoreradmin -d cricket_score -c "ALTER TABLE CricketMatch ADD COLUMN IF NOT EXISTS match_rules_json TEXT;"