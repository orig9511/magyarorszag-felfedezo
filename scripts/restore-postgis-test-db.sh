#!/usr/bin/env bash
set -euo pipefail

if [[ $# -ne 2 ]]; then
  echo "Usage: scripts/restore-postgis-test-db.sh <encrypted-backup.gpg> <momap_test_target>" >&2
  exit 2
fi

archive="$1"
target_database="$2"
: "${MOMAP_POSTGIS_CONTAINER:?Set the local PostGIS container name}"
: "${MOMAP_DB_USER:?Set the database user}"
: "${MOMAP_DB_PASSWORD:?Set the database password}"
: "${MOMAP_BACKUP_PASSPHRASE_FILE:?Set the path to the same protected GPG passphrase file}"

if [[ ! "$target_database" =~ ^momap_test_[A-Za-z0-9_]+$ ]]; then
  echo "Restore target must be an isolated momap_test_* database." >&2
  exit 1
fi
if [[ ! -s "$archive" || ! -s "$MOMAP_BACKUP_PASSPHRASE_FILE" || ! -s "$archive.sha256" ]]; then
  echo "Backup, checksum manifest, or passphrase file is missing." >&2
  exit 1
fi

command -v docker >/dev/null
command -v gpg >/dev/null
command -v sha256sum >/dev/null
archive_dir="$(cd "$(dirname "$archive")" && pwd)"
archive_path="$archive_dir/$(basename "$archive")"
(cd "$archive_dir" && sha256sum --check "$(basename "$archive").sha256")

table_count="$(
  docker exec -e "PGPASSWORD=$MOMAP_DB_PASSWORD" "$MOMAP_POSTGIS_CONTAINER" \
    psql --no-psqlrc --set ON_ERROR_STOP=1 --tuples-only --no-align \
      --username="$MOMAP_DB_USER" --dbname="$target_database" \
      --command="SELECT COUNT(*) FROM pg_tables WHERE schemaname = 'public' AND tablename <> 'spatial_ref_sys'"
)"
if [[ "$table_count" != "0" ]]; then
  echo "Refusing to restore over a non-empty database." >&2
  exit 1
fi

temporary_dir="$(mktemp -d)"
trap 'rm -rf -- "$temporary_dir"' EXIT
umask 077
gpg --batch --yes --pinentry-mode loopback \
  --passphrase-file "$MOMAP_BACKUP_PASSPHRASE_FILE" \
  --decrypt --output "$temporary_dir/database.dump" "$archive_path"

docker exec -i \
  -e "PGPASSWORD=$MOMAP_DB_PASSWORD" \
  "$MOMAP_POSTGIS_CONTAINER" \
  pg_restore --exit-on-error --single-transaction --no-owner --no-privileges \
    --username="$MOMAP_DB_USER" --dbname="$target_database" \
  < "$temporary_dir/database.dump"

echo "Encrypted backup restored to the isolated test database."
