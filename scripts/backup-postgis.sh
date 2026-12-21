#!/usr/bin/env bash
set -euo pipefail

if [[ $# -ne 1 ]]; then
  echo "Usage: scripts/backup-postgis.sh <encrypted-backup.gpg>" >&2
  exit 2
fi

: "${MOMAP_POSTGIS_CONTAINER:?Set the local PostGIS container name}"
: "${MOMAP_DB_USER:?Set the database user}"
: "${MOMAP_DB_PASSWORD:?Set the database password}"
: "${MOMAP_DB_NAME:?Set the database name}"
: "${MOMAP_BACKUP_PASSPHRASE_FILE:?Set the path to a protected GPG passphrase file}"

output="$1"
if [[ -e "$output" || -e "$output.sha256" ]]; then
  echo "Refusing to overwrite an existing backup or checksum." >&2
  exit 1
fi
if [[ ! -s "$MOMAP_BACKUP_PASSPHRASE_FILE" ]]; then
  echo "The GPG passphrase file is missing or empty." >&2
  exit 1
fi

command -v docker >/dev/null
command -v gpg >/dev/null
command -v sha256sum >/dev/null
mkdir -p "$(dirname "$output")"
output_dir="$(cd "$(dirname "$output")" && pwd)"
output_path="$output_dir/$(basename "$output")"
temporary_dir="$(mktemp -d)"
temporary_backup="$output_path.partial"
temporary_checksum="$output_path.sha256.partial"
cleanup() {
  rm -rf -- "$temporary_dir"
  rm -f -- "$temporary_backup" "$temporary_checksum"
}
trap cleanup EXIT
umask 077

docker exec \
  -e "PGPASSWORD=$MOMAP_DB_PASSWORD" \
  "$MOMAP_POSTGIS_CONTAINER" \
  pg_dump --format=custom --no-owner --no-privileges \
    --username="$MOMAP_DB_USER" --dbname="$MOMAP_DB_NAME" \
  > "$temporary_dir/database.dump"

gpg --batch --yes --pinentry-mode loopback \
  --passphrase-file "$MOMAP_BACKUP_PASSPHRASE_FILE" \
  --symmetric --cipher-algo AES256 \
  --output "$temporary_backup" "$temporary_dir/database.dump"

digest="$(sha256sum "$temporary_backup" | awk '{print $1}')"
printf '%s  %s\n' "$digest" "$(basename "$output_path")" > "$temporary_checksum"
chmod 600 "$temporary_backup" "$temporary_checksum"
mv -- "$temporary_backup" "$output_path"
mv -- "$temporary_checksum" "$output_path.sha256"
echo "Encrypted PostGIS backup and SHA-256 manifest created."
