#!/usr/bin/env bash
# Real Compose rendering with a controlled engine state and synthetic credentials.
set -euo pipefail
umask 077
cd "$(dirname "$0")/.."
repo=$PWD
ops=$repo/ops/staging
bash -n "$ops/release.sh"
bash -n "$ops/backup.sh"
bash -n scripts/staging-compose-smoke.sh
python3 - "$ops/validate-release.py" <<'PY'
import ast
import pathlib
import sys
ast.parse(pathlib.Path(sys.argv[1]).read_text())
PY

temp=$(mktemp -d)
trap 'rm -rf -- "$temp"' EXIT
export MOMAP_ROOT=$temp/install
export TEST_DOCKER=$(command -v docker)
export TEST_ENGINE=$temp/engine
export PATH="$temp/bin:$PATH"
mkdir -p "$temp/bin" "$MOMAP_ROOT/private" "$MOMAP_ROOT/releases" "$TEST_ENGINE"
sha=$(git rev-parse HEAD)
for revision in "$sha" "$(git rev-parse HEAD^)"; do
  git clone --quiet --shared --no-checkout "$repo" "$MOMAP_ROOT/releases/$revision"
  git -C "$MOMAP_ROOT/releases/$revision" checkout --quiet --detach "$revision"
  git -C "$MOMAP_ROOT/releases/$revision" remote set-url origin https://github.com/orig9511/magyarorszag-felfedezo.git
  cat > "$MOMAP_ROOT/private/$revision.compose.env" <<CONFIG
MOMAP_RELEASE_TAG=$revision
MOMAP_RUNTIME_ENV_FILE=$MOMAP_ROOT/private/runtime.env
MOMAP_MIGRATION_ENV_FILE=$MOMAP_ROOT/private/migration.env
MOMAP_API_PORT=5278
MOMAP_ALLOWED_ORIGINS=https://momap.online
MOMAP_ADMIN_ORIGINS=https://admin.momap.online
MOMAP_AUTH_COOKIE_SAMESITE=Lax
MOMAP_TRUST_FORWARDED_HEADERS=false
MOMAP_FORWARDED_PROXY=
CONFIG
done
prior=$(git rev-parse HEAD^)
runtime_fixture=$(python3 -c 'import secrets; print(secrets.token_hex(16))')
migration_fixture=$(python3 -c 'import secrets; print(secrets.token_hex(16))')
printf "ConnectionStrings__Momap='Host=postgres.example.test;Port=5432;Database=postgres;Username=momap_staging_runtime;Password=%s;SSL Mode=VerifyFull;Search Path=momap_staging,extensions'\n" "$runtime_fixture" > "$MOMAP_ROOT/private/runtime.env"
printf "ConnectionStrings__Momap='Host=postgres.example.test;Port=5432;Database=postgres;Username=momap_staging_migrate;Password=%s;SSL Mode=VerifyFull;Search Path=momap_staging,extensions'\n" "$migration_fixture" > "$MOMAP_ROOT/private/migration.env"
printf '%s\n' '[momap_migrate]' 'host=postgres.example.test' 'port=5432' 'dbname=postgres' 'user=momap_staging_migrate' 'sslmode=verify-full' > "$MOMAP_ROOT/private/pg_service.conf"
printf '%s\n' 'unused in the simulated engine' > "$MOMAP_ROOT/private/pgpass"
cat > "$temp/bin/docker" <<'SH'
#!/usr/bin/env bash
set -euo pipefail
case "$1" in
  info) [[ ! -e $TEST_ENGINE/unavailable ]] ;;
  version) printf 'fixture-engine\n' ;;
  image)
    tag=${!#}
    cat "$TEST_ENGINE/${tag#momap/}"
    ;;
  inspect) cat "$TEST_ENGINE/running" ;;
  compose)
    if [[ $2 == version ]]; then exec "$TEST_DOCKER" "$@"; fi
    args=("$@")
    while [[ $1 != --env-file ]]; do shift; done
    revision=$(basename "$2" .compose.env)
    shift 2
    for argument; do
      case "$argument" in
        config) exec "$TEST_DOCKER" "${args[@]}" ;;
        build)
          service=${!#}
          printf '%s\n' "$service" >> "$TEST_ENGINE/build-order"
          printf 'sha256:%s\n' "$(printf '%s' "$revision:$service" | sha256sum | cut -d ' ' -f1)" > "$TEST_ENGINE/$service:$revision"
          exit 0 ;;
        stop) exit 0 ;;
        up)
          cat "$TEST_ENGINE/api:$revision" > "$TEST_ENGINE/running"
          exit 0 ;;
        ps)
          if [[ -s $TEST_ENGINE/running ]]; then printf 'fixture-container\n'; fi
          exit 0 ;;
        run)
          if [[ " $* " != *' --entrypoint '* ]]; then touch "$TEST_ENGINE/ran-migration"; fi
          exit 0 ;;
      esac
    done
    exit 1 ;;
  *) exit 1 ;;
esac
SH
cat > "$temp/bin/curl" <<'SH'
#!/usr/bin/env bash
set -eu
[[ ! -e $TEST_ENGINE/unhealthy ]] || exit 1
case "${!#}" in
  */live) printf '{"status":"live"}' ;;
  */ready) printf '{"status":"ready"}' ;;
  *) exit 1 ;;
esac
SH
cat > "$temp/bin/psql" <<'SH'
#!/usr/bin/env bash
case "${!#}" in
  */fingerprint.sql) printf 'fixture rows\n' ;;
  */migration-prefix.sql) cat "$TEST_ENGINE/prefix" ;;
esac
exit 0
SH
chmod +x "$temp/bin/"*
expect() {
  local expected=$1 status=0
  shift
  "$@" > "$temp/log" 2>&1 || status=$?
  if [[ $status != "$expected" ]]; then
    printf 'Expected exit %s, got %s from %s\n' "$expected" "$status" "${1##*/}" >&2
    grep -v -F -e "$runtime_fixture" -e "$migration_fixture" "$temp/log" >&2
    exit 1
  fi
  if grep -Fq -e "$runtime_fixture" -e "$migration_fixture" "$temp/log"; then
    printf 'Unexpected fixture secret in operation output.\n' >&2
    exit 1
  fi
}

release=$ops/release.sh
expect 0 "$release" checkout "$sha"
expect 0 "$release" preflight "$sha"
expect 0 "$release" --dry-run build "$sha"
test ! -e "$TEST_ENGINE/build-order"
expect 5 "$release" migrate "$sha"
expect 5 "$ops/backup.sh" restore "$sha" fixture
expect 5 "$ops/backup.sh" check "$sha"
mv "$MOMAP_ROOT/private/runtime.env" "$temp/runtime"
expect 3 "$release" preflight "$sha"
mv "$temp/runtime" "$MOMAP_ROOT/private/runtime.env"
chmod 644 "$MOMAP_ROOT/private/runtime.env"
expect 3 "$release" preflight "$sha"
chmod 600 "$MOMAP_ROOT/private/runtime.env"
touch "$TEST_ENGINE/unavailable"
expect 4 "$release" preflight "$sha"
rm "$TEST_ENGINE/unavailable"
expect 0 "$release" build "$sha"
expect 0 "$release" build "$sha"
printf 'migrate\napi\nworker\n' | cmp - "$TEST_ENGINE/build-order"
expect 5 "$release" migrate "$sha" "--approve=$sha"
printf 'fixture rows\n' | sha256sum | cut -d ' ' -f1 > "$MOMAP_ROOT/private/$sha.recovery"
printf '%s\n' '20261231121212_UnreviewedMigration' > "$TEST_ENGINE/prefix"
expect 5 "$release" migrate "$sha" "--approve=$sha"
test ! -e "$TEST_ENGINE/ran-migration"
printf '%s\n' '20261221145601_InitialDatabase' > "$TEST_ENGINE/prefix"
expect 0 "$release" migrate "$sha" "--approve=$sha"
test -e "$TEST_ENGINE/ran-migration"
expect 5 "$release" rollback "$sha" "--approve=$sha"
expect 0 "$release" start "$sha"
test "$(<"$MOMAP_ROOT/private/active-release")" == "$sha"
expect 0 "$release" build "$prior"
expect 5 "$release" rollback "$prior"
touch "$TEST_ENGINE/unhealthy"
expect 4 "$release" rollback "$prior" "--approve=$prior"
test "$(<"$MOMAP_ROOT/private/active-release")" == "$sha"
rm "$TEST_ENGINE/unhealthy"
expect 0 "$release" rollback "$prior" "--approve=$prior"
test "$(<"$MOMAP_ROOT/private/active-release")" == "$prior"
touch "$TEST_ENGINE/unhealthy"
expect 4 "$release" start "$sha"
test "$(<"$MOMAP_ROOT/private/active-release")" == "$prior"
rm "$TEST_ENGINE/unhealthy"
expect 0 "$release" rollback "$prior" "--approve=$prior"
cmp "$TEST_ENGINE/running" "$TEST_ENGINE/api:$prior"
printf 'sha256:%064d\n' 0 > "$TEST_ENGINE/api:$sha"
expect 5 "$release" start "$sha"
test "$(<"$MOMAP_ROOT/private/active-release")" == "$prior"
printf 'PASS preflight, private settings, approval, serial builds, image IDs, failed health and rollback control flow.\n'
