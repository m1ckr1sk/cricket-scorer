#!/bin/sh
set -eu

has_history_table="$(psql -tAqc "SELECT to_regclass('public.flyway_schema_history') IS NOT NULL;")"
is_schema_missing="f"

if [ "$has_history_table" = "t" ]; then
  is_schema_missing="$(psql -tAqc "SELECT to_regclass('public.innings') IS NULL;")"
fi

if [ "$has_history_table" = "t" ] && [ "$is_schema_missing" = "t" ]; then
  echo "Flyway history exists but schema is incomplete. Resetting Flyway history to allow a clean migration run."
  psql -v ON_ERROR_STOP=1 -c "DROP TABLE flyway_schema_history;"
fi

echo "Running Flyway repair to clean up any failed migrations."
flyway repair
exec flyway migrate
