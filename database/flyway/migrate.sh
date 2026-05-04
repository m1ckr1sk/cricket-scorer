#!/bin/sh
set -eu

has_history_table="$(psql -tAqc "SELECT to_regclass('public.flyway_schema_history') IS NOT NULL;")"
has_stale_baseline="f"
is_schema_missing="f"

if [ "$has_history_table" = "t" ]; then
  has_stale_baseline="$(psql -tAqc "SELECT EXISTS (SELECT 1 FROM flyway_schema_history WHERE type = 'BASELINE' AND version = '1.0.0.0');")"
  is_schema_missing="$(psql -tAqc "SELECT to_regclass('public.innings') IS NULL;")"
fi

if [ "$has_stale_baseline" = "t" ] && [ "$is_schema_missing" = "t" ]; then
  echo "Removing stale Flyway baseline history so the initial schema migration can run."
  psql -v ON_ERROR_STOP=1 -c "DROP TABLE flyway_schema_history;"
fi

exec flyway migrate
