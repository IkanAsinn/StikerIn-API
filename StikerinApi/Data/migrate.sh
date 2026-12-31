#!/usr/bin/env bash
# Applies the scripts in Data/Scripts that this database does not have yet, in order.
#
#   PGHOST=... PGUSER=... PGPASSWORD=... PGDATABASE=... bash StikerinApi/Data/migrate.sh
#
# Needs only psql, which reads the PG* variables itself. Applied scripts are recorded in
# public.schema_migrations, so running it again is safe. Each script and its record are one transaction:
# if a script fails, nothing of it is kept, the later ones are not run, and the exit code is not 0.
#
# A database whose scripts were applied by hand has no records, and running old scripts again would put old
# functions back, so that is refused. Set MIGRATE_BASELINE to the number of the last script it already has
# (e.g. 010) to record that script and the ones before it as applied, without running them.
set -euo pipefail

scripts_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/Scripts"
shopt -s nullglob
scripts=("$scripts_dir"/[0-9][0-9][0-9]_*.sql)

if [ "${#scripts[@]}" -eq 0 ]; then
  echo "No SQL scripts found in $scripts_dir" >&2
  exit 1
fi

baseline="${MIGRATE_BASELINE:-}"
if [ -n "$baseline" ] && ! [[ "$baseline" =~ ^[0-9]{3}$ ]]; then
  echo "MIGRATE_BASELINE must be a script number such as 010" >&2
  exit 1
fi

for attempt in $(seq 1 30); do
  pg_isready --quiet && break
  if [ "$attempt" -eq 30 ]; then
    echo "The database is not reachable" >&2
    exit 1
  fi
  sleep 1
done

# One psql session for all scripts, so the advisory lock keeps a second run waiting until this one is done.
{
  cat <<'SQL'
SET client_min_messages = warning;
SELECT pg_advisory_lock(hashtext('stikerin_schema_migrations')) \g /dev/null
CREATE TABLE IF NOT EXISTS public.schema_migrations
(
    script_name      text        PRIMARY KEY,
    utc_applied_date timestamptz NOT NULL DEFAULT now()
);
SQL
  if [ -n "$baseline" ]; then
    for script in "${scripts[@]}"; do
      name="$(basename "$script")"
      [[ "${name:0:3}" > "$baseline" ]] && continue
      cat <<SQL
INSERT INTO public.schema_migrations (script_name)
SELECT '$name' WHERE to_regclass('public.users') IS NOT NULL
ON CONFLICT DO NOTHING;
SQL
    done
  fi
  cat <<'SQL'
DO $$
BEGIN
    IF to_regclass('public.users') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM public.schema_migrations) THEN
        RAISE EXCEPTION 'This database has tables but no migration records. Nothing was run. Set MIGRATE_BASELINE to the number of the last script it already has.';
    END IF;
END
$$;
SQL
  for script in "${scripts[@]}"; do
    name="$(basename "$script")"
    cat <<SQL
SELECT NOT EXISTS (SELECT 1 FROM public.schema_migrations WHERE script_name = '$name') AS is_pending \gset
\if :is_pending
\echo Applying $name
BEGIN;
\i $script
INSERT INTO public.schema_migrations (script_name) VALUES ('$name');
COMMIT;
\else
\echo Already applied: $name
\endif
SQL
  done
  echo "\\echo Database is up to date"
} | psql --no-psqlrc --quiet --set ON_ERROR_STOP=1
