#!/usr/bin/env bash
set +x
set -euo pipefail
umask 077

ops=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)
root=${MOMAP_ROOT:-/opt/momap}
origin=https://github.com/orig9511/magyarorszag-felfedezo.git
project=momap-staging
services=(migrate api worker)

usage() {
  cat <<'HELP'
Usage: release.sh [--dry-run] <command> <full SHA> [--approve=<same SHA>]
  checkout | preflight | build | model | db-check | db-verify | db-grant
  quiesce | migrate | start | worker-start | worker-stop | status | rollback
Use MOMAP_ROOT to select the operational directory. Staging uses Compose project
momap-staging. See docs/ops/STAGING-DEPLOYMENT.md.
HELP
}

die() { printf '%s\n' "$2" >&2; exit "$1"; }
quiet() { "$@" >/dev/null 2>&1 || die 4 'Operation failed. Inspect private diagnostics on the owner host.'; }
need() { command -v "$1" >/dev/null || die 3 "Missing prerequisite: $1"; }
private_file() {
  [[ -f $1 && ! -L $1 && -r $1 && -s $1 && -O $1 && $(stat -c '%a' "$1") == 600 ]] ||
    die 3 "Expected a nonempty owner-owned mode-0600 file: ${1##*/}"
}

dry=false
if [[ ${1:-} == --dry-run ]]; then dry=true; shift; fi
if [[ ${1:-} == --help || $# == 0 ]]; then usage; exit 0; fi
[[ $# == 2 || $# == 3 ]] || die 2 'Expected a command and full reviewed commit SHA.'
action=$1
sha=$2
[[ $sha =~ ^[0-9a-f]{40}$ ]] || die 2 'Expected a full lowercase commit SHA.'
case "$action" in
  checkout|preflight|build|model|db-check|db-verify|db-grant|quiesce|migrate|start|worker-start|worker-stop|status|rollback) ;;
  *) usage; exit 2 ;;
esac
case "$action" in
  migrate|db-grant|rollback)
    [[ ${3:-} == "--approve=$sha" || $dry == true ]] || die 5 "Explicit approval required: --approve=$sha" ;;
  *) [[ $# == 2 ]] || die 2 'Unexpected approval argument.' ;;
esac

for cmd in git stat flock; do need "$cmd"; done
[[ $root == /* && -d $root && -w $root ]] || die 3 'MOMAP_ROOT must be an existing writable absolute directory.'
root=$(realpath "$root")
private=$root/private
releases=$root/releases
release=$releases/$sha
config=$private/$sha.compose.env
manifest=$private/$sha.images
working=

cleanup() { if [[ -n $working ]]; then rm -rf -- "$working"; fi; }
trap cleanup EXIT

checkout_valid() {
  [[ -d $release && ! -L $release && $(git -C "$release" rev-parse --show-toplevel 2>/dev/null) == "$release" &&
    $(git -C "$release" rev-parse HEAD 2>/dev/null) == "$sha" &&
    $(git -C "$release" remote get-url origin 2>/dev/null) == "$origin" &&
    -z $(git -C "$release" status --porcelain --untracked-files=all --ignored) ]] ||
    die 3 'Release checkout is missing, dirty, or differs from the requested commit/origin.'
}

lock() {
  mkdir -p -m 700 -- "$private" "$releases"
  [[ -d $private && ! -L $private && -O $private && $(stat -c '%a' "$private") == 700 ]] ||
    die 3 'The private directory must be owner-owned with mode 0700.'
  [[ -d $releases && ! -L $releases ]] || die 3 'Invalid releases directory.'
  exec 9>"$private/staging.lock"
  flock -n 9 || die 5 'Another staging operation is running.'
}

if [[ $action == checkout ]]; then
  if [[ -e $release || -L $release ]]; then checkout_valid; printf 'Checkout already verified: %s\n' "$sha"; exit 0; fi
  if $dry; then printf 'Would fetch reviewed commit %s into %s\n' "$sha" "$release"; exit 0; fi
  lock
  [[ ! -e $release && ! -L $release ]] || die 5 'Release appeared while waiting for the lock; retry.'
  working=$(mktemp -d "$releases/.checkout.XXXXXX")
  git -C "$working" init --quiet
  git -C "$working" remote add origin "$origin"
  quiet git -C "$working" fetch --no-tags --depth=1 origin "$sha"
  quiet git -C "$working" checkout --detach FETCH_HEAD
  [[ $(git -C "$working" rev-parse HEAD) == "$sha" ]] || die 3 'Fetched commit did not match.'
  mv -T -n -- "$working" "$release"
  [[ ! -e $working ]] || die 5 'Refusing to overwrite an existing release.'
  working=
  printf 'Checkout verified: %s\n' "$sha"
  exit 0
fi

checkout_valid
for cmd in docker curl python3; do need "$cmd"; done
[[ -d $private && ! -L $private && -O $private && $(stat -c '%a' "$private") == 700 ]] ||
  die 3 'The private directory must be owner-owned with mode 0700.'
private_file "$config"
# Avoid overrides from an interactive shell and refuse executable or free-form release settings.
unset COMPOSE_FILE COMPOSE_PROJECT_NAME COMPOSE_PROFILES COMPOSE_ENV_FILES
unset MOMAP_RELEASE_TAG MOMAP_RUNTIME_ENV_FILE MOMAP_MIGRATION_ENV_FILE MOMAP_API_PORT
unset MOMAP_ALLOWED_ORIGINS MOMAP_ADMIN_ORIGINS MOMAP_AUTH_COOKIE_SAMESITE
unset MOMAP_TRUST_FORWARDED_HEADERS MOMAP_FORWARDED_PROXY MOMAP_CA_FILE
ca=$private/supabase-ca.crt
compose=(docker compose --project-name "$project" --project-directory "$release" --env-file "$config" -f "$release/compose.staging.yaml")
if [[ -f $ca ]]; then
  [[ ! -L $ca && -r $ca ]] || die 3 'Invalid provider CA file.'
  export MOMAP_CA_FILE=$ca
  compose+=(-f "$ops/compose.ca.yaml")
fi
quiet docker info
quiet docker compose version
metadata=$(python3 "$ops/validate-release.py" files "$root" "$sha") || exit "$?"
read -r api_port <<< "$metadata"
{
  "${compose[@]}" --profile migration config --format json 2>/dev/null |
    python3 "$ops/validate-release.py" compose "$root" "$sha"
} || die 3 'Compose configuration is invalid or does not meet the staging policy.'

if $dry; then printf 'PASS preflight. Would execute %s for %s.\n' "$action" "$sha"; exit 0; fi
case "$action" in
  preflight|model|db-check|db-verify|status) ;;
  *) lock ;;
esac

record() {
  local service tag id
  for service in "${services[@]}"; do
    tag="momap/$service:$sha"
    id=$(docker image inspect --format '{{.Id}}' "$tag" 2>/dev/null) || return 1
    [[ $id =~ ^sha256:[0-9a-f]{64}$ ]] || return 1
    printf '%s %s\n' "$tag" "$id"
  done
}

verify_images() {
  private_file "$manifest"
  local actual
  actual=$(record) || die 5 'A recorded release image is unavailable.'
  [[ $actual == "$(<"$manifest")" ]] || die 5 'Image IDs differ from the immutable release record.'
}

runtime_container_matches() {
  local id expected actual
  id=$("${compose[@]}" ps -q "$1")
  [[ -n $id ]] || die 4 "No running $1 container."
  expected=$(docker image inspect --format '{{.Id}}' "momap/$1:$sha")
  actual=$(docker inspect --format '{{.Image}}' "$id")
  [[ $actual == "$expected" ]] || die 5 "The running $1 does not match this release."
}

check_health() {
  local endpoint expected actual
  for endpoint in live ready; do
    if [[ $endpoint == live ]]; then expected=live; else expected=ready; fi
    actual=$(curl -fsS --noproxy '*' --max-time 10 "http://127.0.0.1:$api_port/health/$endpoint" 2>/dev/null) ||
      die 4 "API $endpoint failed. Keep ingress closed."
    [[ $actual == "{\"status\":\"$expected\"}" ]] || die 4 "Unexpected API $endpoint response."
  done
}

check_model() {
  quiet "${compose[@]}" --profile migration run --rm --no-deps --pull never --entrypoint dotnet migrate \
    tool run dotnet-ef migrations has-pending-model-changes --project services/Momap.Infrastructure \
    --startup-project services/Momap.Api --context MomapDbContext
}

check_migration_prefix() {
  local actual expected migration base
  actual=$(db migrate -qAt -f "$ops/migration-prefix.sql" 2>/dev/null) ||
    die 5 'Private migration history could not be verified.'
  expected=$(
    for migration in "$release"/services/Momap.Infrastructure/Persistence/Migrations/[0-9]*.cs; do
      base=${migration##*/}
      if [[ $base =~ ^[0-9]{14}_[a-zA-Z0-9_]+\.cs$ ]]; then printf '%s\n' "${base%.cs}"; fi
    done | LC_ALL=C sort
  )
  [[ -n $expected && ( -z $actual || "$expected"$'\n' == "$actual"$'\n'* ) ]] ||
    die 5 'Database migration history diverges from the reviewed release.'
}

mark_active() {
  working=$(mktemp "$private/.active.XXXXXX")
  printf '%s\n' "$sha" > "$working"
  mv -T -- "$working" "$private/active-release"
  working=
}

db() {
  need psql
  private_file "$private/pg_service.conf"
  private_file "$private/pgpass"
  export PGSERVICEFILE=$private/pg_service.conf PGPASSFILE=$private/pgpass
  local role=$1; shift
  python3 "$ops/validate-release.py" service "$root" "$sha" "$role" || exit "$?"
  psql -X -v ON_ERROR_STOP=1 "service=momap_$role sslmode=verify-full" "$@"
}

case "$action" in
  preflight)
    printf 'PASS checkout and Compose policy for %s\n' "$sha"
    hostname -s
    docker version --format '{{.Server.Version}}'
    docker compose version
    df -h "$root"
    free -h
    ;;
  build)
    if [[ -e $manifest || -L $manifest ]]; then verify_images; printf 'Recorded images already verified.\n'; exit 0; fi
    for service in "${services[@]}"; do
      printf 'Building %s serially.\n' "$service"
      quiet "${compose[@]}" --profile migration build "$service"
    done
    working=$(mktemp "$private/.images.XXXXXX")
    record > "$working" || die 4 'Could not record image IDs.'
    ln -- "$working" "$manifest" || die 5 'An image record already exists.'
    rm -- "$working"
    working=
    ;;
  model)
    verify_images
    check_model
    printf 'PASS EF snapshot matches the model.\n'
    ;;
  db-check)
    for service in migrate runtime; do
      db "$service" -f "$ops/connectivity.sql" 2>/dev/null || die 4 "Database gate failed for $service."
    done
    ;;
  db-verify) db migrate -f "$ops/verify.sql" 2>/dev/null || die 4 'Private schema verification failed.' ;;
  db-grant)
    db migrate -f "$ops/connectivity.sql" >/dev/null 2>&1 || die 4 'Grant database gate failed.'
    db migrate -f "$ops/grant-runtime.sql" 2>/dev/null || die 4 'Restricted grants failed.'
    ;;
  quiesce) quiet "${compose[@]}" stop api worker ;;
  migrate)
    verify_images
    running=$("${compose[@]}" ps --status running --status restarting --status paused -q api worker) ||
      die 4 'Cannot inspect application containers.'
    [[ -z $running ]] || die 5 'Stop application writers and verify recovery before migration.'
    "$ops/backup.sh" check "$sha"
    db migrate -f "$ops/connectivity.sql" >/dev/null 2>&1 || die 4 'Migration database gate failed.'
    check_model
    check_migration_prefix
    quiet "${compose[@]}" --profile migration run --rm --no-deps --pull never migrate
    db migrate -f "$ops/verify.sql" 2>/dev/null || die 4 'Post-migration schema verification failed.'
    ;;
  start|rollback)
    verify_images
    if [[ $action == rollback ]]; then
      [[ -f $private/active-release && $(<"$private/active-release") =~ ^[0-9a-f]{40}$ ]] ||
        die 5 'No previously healthy release is recorded. Use start for a first deployment.'
      db migrate -f "$ops/verify.sql" >/dev/null 2>&1 ||
        die 5 'Database does not match the reviewed RC1 schema. Use the recovery procedure.'
    fi
    quiet "${compose[@]}" stop worker
    quiet "${compose[@]}" up -d --wait --wait-timeout 120 --no-build --pull never api
    runtime_container_matches api
    check_health
    mark_active
    printf 'PASS API live and ready: %s\n' "$sha"
    ;;
  worker-start)
    verify_images
    runtime_container_matches api
    quiet "${compose[@]}" up -d --wait --wait-timeout 120 --no-deps --no-build --pull never worker
    runtime_container_matches worker
    ;;
  worker-stop) quiet "${compose[@]}" stop worker ;;
  status)
    if [[ -f $private/active-release ]]; then
      active=$(<"$private/active-release")
      [[ $active =~ ^[0-9a-f]{40}$ ]] || die 3 'The active release marker is invalid.'
      printf 'Last healthy release: %s\n' "$active"
    fi
    quiet "${compose[@]}" ps --all
    "${compose[@]}" ps --all --format 'table {{.Service}}\t{{.Image}}\t{{.Status}}'
    ;;
esac
