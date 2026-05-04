#!/bin/sh
set -eu

has_history_table="$(psql -tAqc "SELECT to_regclass('public.flyway_schema_history') IS NOT NULL;")"
is_schema_present="$(psql -tAqc "SELECT to_regclass('public.innings') IS NOT NULL;")"

echo "Flyway history table exists: $has_history_table"
echo "Schema (innings table) present: $is_schema_present"

if [ "$has_history_table" = "t" ]; then
  is_schema_missing="$(psql -tAqc "SELECT to_regclass('public.innings') IS NULL;")"

  if [ "$is_schema_missing" = "t" ]; then
    echo "Flyway history exists but schema is incomplete. Resetting Flyway history to allow a clean migration run."
    psql -v ON_ERROR_STOP=1 -c "DROP TABLE flyway_schema_history;"
    has_history_table="f"
  fi
fi

if [ "$has_history_table" = "f" ] && [ "$is_schema_present" = "t" ]; then
  echo "Schema exists but no Flyway history. Baselining at V1.0.0.0 so existing tables are not re-created."
  flyway -baselineVersion=1.0.0.0 -baselineDescription="Adopt existing schema" baseline
fi

echo "Running Flyway repair to clean up any failed migrations."
flyway repair
exec flyway migrate
