#!/usr/bin/env sh
# Dumps the Compose database, then proves the dump restores by loading it into a scratch database
# and comparing row counts. A backup that was never restored is only a hope.
#   sh scripts/backup.sh [output-directory]
set -eu
cd "$(dirname "$0")/.."
target="${1:-backups}"
mkdir -p "$target"
file="$target/gestionpret-$(date +%Y%m%d-%H%M%S).dump"
psql() { docker compose exec -T db psql -U gestionpret -v ON_ERROR_STOP=1 "$@"; }
counts() {
  psql -d "$1" -Atc 'SELECT (SELECT count(*) FROM loan_applications), (SELECT count(*) FROM audit_entries), (SELECT count(*) FROM "AspNetUsers")'
}

docker compose exec -T db pg_dump -U gestionpret -Fc gestionpret > "$file"

psql -d postgres -qc 'DROP DATABASE IF EXISTS restore_check' -c 'CREATE DATABASE restore_check'
trap 'psql -d postgres -qc "DROP DATABASE IF EXISTS restore_check"' EXIT
docker compose exec -T db pg_restore -U gestionpret -d restore_check --exit-on-error < "$file"

expected=$(counts gestionpret)
restored=$(counts restore_check)
if [ "$expected" != "$restored" ]; then
  echo "Restore mismatch: expected $expected, got $restored" >&2
  exit 1
fi
echo "Backup verified: $file (files|audit lines|users = $restored)"
