#!/usr/bin/env bash
set +x
set -euo pipefail
umask 077

ops=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)
root=${MOMAP_ROOT:-/opt/momap}

die() { printf '%s\n' "$2" >&2; exit "$1"; }
if [[ ${1:-} == --help || $# == 0 ]]; then
  cat <<'HELP'
Usage:
  backup.sh [--dry-run] create <SHA> <unique-label>
  backup.sh [--dry-run] restore <SHA> <label> --approve-disposable-restore
  backup.sh check <SHA>
Back up the private staging schema with age. Restore only to momap_test_* or
momap_restore_* via the separate momap_restore service. See the owner guide.
HELP
  exit 0
fi
dry=false
if [[ $1 == --dry-run ]]; then dry=true; shift; fi
[[ $# -ge 2 && $2 =~ ^[0-9a-f]{40}$ ]] || die 2 'Expected an operation and full reviewed commit SHA.'
action=$1
sha=$2
label=${3:-}
case "$action" in
  create) [[ $# == 3 ]] || die 2 'Expected a unique backup label.' ;;
  restore)
    [[ $# == 4 && $4 == --approve-disposable-restore || $dry == true && $# == 3 ]] ||
      die 5 'Explicit approval required: --approve-disposable-restore' ;;
  check) [[ $# == 2 && $dry == false ]] || die 2 'Invalid recovery verification arguments.' ;;
  *) die 2 'Unknown backup operation.' ;;
esac
[[ $action == check || $label =~ ^[a-zA-Z0-9][a-zA-Z0-9_-]{0,62}$ ]] || die 2 'Invalid backup label.'
[[ $root == /* && -d $root && -w $root ]] || die 3 'MOMAP_ROOT must be an existing writable absolute directory.'
root=$(realpath "$root")
private=$root/private
backups=$root/backups
proof=$private/$sha.recovery
[[ -d $private && ! -L $private && -O $private && $(stat -c '%a' "$private") == 700 ]] ||
  die 3 'The private directory must be owner-owned with mode 0700.'

for cmd in psql python3 sha256sum flock; do command -v "$cmd" >/dev/null || die 3 "Missing prerequisite: $cmd"; done
if [[ $action != check ]]; then
  for cmd in age pg_dump pg_restore; do command -v "$cmd" >/dev/null || die 3 "Missing prerequisite: $cmd"; done
  [[ $(pg_dump --version) =~ PostgreSQL\)\ 17\. ]] || die 3 'Use the PostgreSQL 17 client tools.'
fi
for file in pg_service.conf pgpass; do
  [[ -f $private/$file && ! -L $private/$file && -O $private/$file && $(stat -c '%a' "$private/$file") == 600 ]] ||
    die 3 "Expected a private owner-owned mode-0600 $file."
done
export PGSERVICEFILE=$private/pg_service.conf PGPASSFILE=$private/pgpass
python3 "$ops/validate-release.py" service "$root" "$sha" migrate || exit "$?"
source='service=momap_migrate sslmode=verify-full'
target='service=momap_restore sslmode=verify-full'
sql=(psql -X -v ON_ERROR_STOP=1 -qAt)
fingerprint() { "${sql[@]}" "$1" -f "$ops/fingerprint.sql" | sha256sum | cut -d ' ' -f1; }
source_fingerprint() {
  "${sql[@]}" "$source" -f "$ops/connectivity.sql" >/dev/null && fingerprint "$source"
}

if [[ $action == check ]]; then
  [[ -f $proof && ! -L $proof && -O $proof && $(stat -c '%a' "$proof") == 600 ]] ||
    die 5 'No verified recovery receipt for this release.'
  [[ $(<"$proof") =~ ^[0-9a-f]{64}$ ]] || die 5 'Invalid recovery receipt.'
  current=$(source_fingerprint 2>/dev/null) || die 4 'Cannot verify recovery against the current source.'
  [[ $current == "$(<"$proof")" ]] || die 5 'Source differs from the restored backup. Repeat recovery verification.'
  printf 'PASS recovery fingerprint matches the quiesced source.\n'
  exit 0
fi
if [[ $action == restore ]]; then
  python3 "$ops/validate-release.py" service "$root" "$sha" restore || exit "$?"
fi
if $dry; then printf 'Would execute %s for %s using backup label %s.\n' "$action" "$sha" "$label"; exit 0; fi

exec 9>"$private/staging.lock"
flock -n 9 || die 5 'Another staging operation is running.'
mkdir -p -m 700 -- "$backups"
[[ -d $backups && ! -L $backups && -O $backups && $(stat -c '%a' "$backups") == 700 ]] ||
  die 3 'The backup directory must be owner-owned with mode 0700.'
folder=$backups/$label
working=
trap 'if [[ -n $working ]]; then rm -rf -- "$working"; fi' EXIT

if [[ $action == create ]]; then
  [[ ! -e $folder && ! -L $folder ]] || die 5 'Backup label already exists.'
  recipient=$private/age-recipient.txt
  [[ -f $recipient && ! -L $recipient ]] || die 3 'Missing age recipient file.'
  working=$(mktemp -d "$backups/.backup.XXXXXX")
  before=$(source_fingerprint 2>/dev/null) || die 4 'Source version, connection or fingerprint check failed.'
  (pg_dump --dbname="$source" -Fc --schema=momap_staging --no-acl |
    age -R "$recipient" -o "$working/momap.dump.age") 2>/dev/null || die 4 'Encrypted backup failed.'
  after=$(source_fingerprint 2>/dev/null) || die 4 'Source fingerprint check failed.'
  [[ $before == "$after" ]] || die 5 'Source changed during backup. Keep writers quiesced and retry.'
  printf '%s\n' "$before" > "$working/source.fingerprint"
  printf '%s\n' "$sha" > "$working/release"
  (cd "$working"; sha256sum momap.dump.age source.fingerprint release > SHA256SUMS)
  mv -T -n -- "$working" "$folder"
  [[ ! -e $working ]] || die 5 'Refusing to overwrite an existing backup.'
  working=
  printf 'PASS encrypted backup created: %s\n' "$label"
  exit 0
fi

identity=${MOMAP_AGE_IDENTITY:-$private/age-restore.key}
[[ -f $identity && ! -L $identity && -O $identity && $(stat -c '%a' "$identity") == 600 ]] ||
  die 3 'A mode-0600 age recovery identity is required.'
[[ -d $folder && ! -L $folder && -O $folder && $(stat -c '%a' "$folder") == 700 ]] || die 3 'Backup directory is missing or unsafe.'
for name in SHA256SUMS momap.dump.age source.fingerprint release; do
  [[ -f $folder/$name && ! -L $folder/$name && -O $folder/$name && $(stat -c '%a' "$folder/$name") == 600 ]] ||
    die 3 'Backup files are missing or unsafe.'
done
(cd "$folder"; sha256sum momap.dump.age source.fingerprint release | cmp -s - SHA256SUMS) || die 5 'Backup checksum mismatch.'
[[ $(<"$folder/release") == "$sha" && $(<"$folder/source.fingerprint") =~ ^[0-9a-f]{64}$ ]] ||
  die 5 'Backup metadata does not match the reviewed release.'
# Only an empty, separately configured disposable database is eligible.
target_info=$("${sql[@]}" "$target" -c "
  SELECT current_database(), current_user, n.nspname
  FROM pg_extension e JOIN pg_namespace n ON n.oid = e.extnamespace
  WHERE e.extname='postgis' AND e.extversion='3.3.7'
    AND current_setting('server_version_num')::integer / 10000 = 17
    AND to_regnamespace('momap_staging') IS NULL
    AND NOT EXISTS (SELECT FROM pg_class WHERE relnamespace='public'::regnamespace AND relkind IN ('r','p'))
    AND EXISTS (SELECT FROM pg_stat_ssl WHERE pid=pg_backend_pid() AND ssl);
" 2>/dev/null) || die 4 'Disposable restore preflight failed.'
[[ $target_info =~ ^momap_(test|restore)_[a-zA-Z0-9_]+\|momap_staging_migrate\|[a-z_][a-z_0-9]*$ ]] ||
  die 5 'Restore target must be an empty disposable PG17/PostGIS 3.3.7 database.'
# Authenticate the whole encrypted stream before a database transaction can commit.
age -d -i "$identity" "$folder/momap.dump.age" 2>/dev/null |
  pg_restore --file=/dev/null --no-owner --no-acl >/dev/null 2>&1 || die 5 'Archive authentication or format verification failed.'
iv=$(fingerprint "$source" 2>/dev/null) || die 4 'Cannot verify the current source.'
[[ $iv == "$(<"$folder/source.fingerprint")" ]] || die 5 'Source changed. Create a fresh backup before issuing a deployment receipt.'
(age -d -i "$identity" "$folder/momap.dump.age" |
  pg_restore --dbname="$target" --exit-on-error --single-transaction --no-owner --no-acl) 2>/dev/null ||
  die 4 'Disposable restore failed.'
restored=$(fingerprint "$target" 2>/dev/null) || die 4 'Cannot fingerprint the restored database.'
[[ $restored == "$iv" ]] || die 5 'Restored rows or sequences differ from source.'
working=$(mktemp "$private/.proof.XXXXXX")
printf '%s\n' "$restored" > "$working"
mv -T -- "$working" "$proof"
working=
printf 'PASS archive restored to disposable target and fingerprint matched: %s\n' "$label"
