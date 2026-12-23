#!/usr/bin/env bash
# Full container rehearsal against a fresh throwaway PostGIS instance.
set -euo pipefail
cd "$(dirname "$0")/.."
project="momap-staging-smoke-${GITHUB_RUN_ID:-$$}"
temp_dir=$(mktemp -d)
chmod 700 "$temp_dir"
export MOMAP_RELEASE_TAG="$project"
export MOMAP_API_PORT="${MOMAP_SMOKE_PORT:-5288}"
export MOMAP_ALLOWED_ORIGINS=https://public.example.test
export MOMAP_ADMIN_ORIGINS=https://admin.example.test
export MOMAP_AUTH_COOKIE_SAMESITE=None
export MOMAP_RUNTIME_ENV_FILE="$temp_dir/runtime.env"
export MOMAP_MIGRATION_ENV_FILE="$temp_dir/migration.env"
printf '%s\n' 'ConnectionStrings__Momap=Host=postgis;Port=5432;Database=momap_test_staging_smoke;Username=momap;Password=fixture-only' > "$MOMAP_RUNTIME_ENV_FILE"
cp "$MOMAP_RUNTIME_ENV_FILE" "$MOMAP_MIGRATION_ENV_FILE"
cat > "$temp_dir/postgis.yaml" <<'YAML'
services:
  postgis:
    image: postgis/postgis:17-3.4@sha256:d0b5a6ecab18997637f55a83cb4a9467391de5645916cfa1b6f2a8d19eee7be5
    environment:
      POSTGRES_USER: momap
      POSTGRES_PASSWORD: fixture-only
      POSTGRES_DB: momap_test_staging_smoke
    tmpfs:
      - /var/lib/postgresql/data
    healthcheck:
      test: ["CMD-SHELL", "pg_isready -U momap -d momap_test_staging_smoke"]
      interval: 2s
      timeout: 3s
      retries: 20
YAML
compose=(docker compose --project-name "$project" -f compose.staging.yaml -f "$temp_dir/postgis.yaml")
cleanup() {
  "${compose[@]}" --profile migration down --volumes --remove-orphans
  rm -rf -- "$temp_dir"
}
trap cleanup EXIT

"${compose[@]}" config --quiet
"${compose[@]}" up -d --wait --wait-timeout 90 postgis
"${compose[@]}" --profile migration build migrate api worker
"${compose[@]}" --profile migration run --rm --no-deps migrate
"${compose[@]}" up -d --wait --wait-timeout 120 api worker

base="http://127.0.0.1:$MOMAP_API_PORT"
curl -fsS "$base/health/live" | jq -e '.status == "live"'
curl -fsS "$base/health/ready" | jq -e '.status == "ready"'
test "$(curl -sS -o /dev/null -w '%{http_code}' "$base/api/admin/session")" = 401
curl -fsS -X OPTIONS -H 'Origin: https://admin.example.test'   -H 'Access-Control-Request-Method: POST' -H 'Access-Control-Request-Headers: X-Momap-CSRF,Content-Type'   -D "$temp_dir/cors.headers" -o /dev/null "$base/api/admin/auth/login"
grep -qi '^access-control-allow-origin: https://admin.example.test' "$temp_dir/cors.headers"
grep -qi '^access-control-allow-credentials: true' "$temp_dir/cors.headers"
curl -fsS -X OPTIONS -H 'Origin: https://public.example.test'   -H 'Access-Control-Request-Method: POST' -D "$temp_dir/public.headers" -o /dev/null "$base/api/admin/auth/login"
if grep -qi '^access-control-allow-origin:' "$temp_dir/public.headers"; then
  printf '%s\n' 'Public origin received admin CORS permissions.' >&2
  exit 1
fi

# Keep fixture cookie and CSRF token out of stdout and process arguments.
curl -fsS -D "$temp_dir/auth.headers" -o "$temp_dir/token.json" "$base/api/admin/auth/antiforgery"
grep -qi '^set-cookie: __Host-Momap-CSRF=.*;.*secure' "$temp_dir/auth.headers"
grep -qi '^set-cookie: __Host-Momap-CSRF=.*;.*samesite=none' "$temp_dir/auth.headers"
{
  awk 'tolower($1)=="set-cookie:" && $2 ~ /^__Host-Momap-CSRF=/ {sub(/;.*$/,"",$2); print "Cookie: " $2}' "$temp_dir/auth.headers"
  jq -r '"X-Momap-CSRF: " + .requestToken' "$temp_dir/token.json"
} > "$temp_dir/auth.request"
test "$(wc -l < "$temp_dir/auth.request")" -eq 2
"${compose[@]}" up -d --wait --wait-timeout 90 --force-recreate api
test "$(curl -sS -o /dev/null -w '%{http_code}' -H "@$temp_dir/auth.request"   -H 'Content-Type: application/json' --data '{"email":"missing@example.test","password":"fixture-only"}'   "$base/api/admin/auth/login")" = 401
"${compose[@]}" logs --no-color worker | grep -q 'Data Engine is disabled'
test "$("${compose[@]}" exec -T postgis psql -U momap -d momap_test_staging_smoke -Atc 'SELECT count(*) FROM scrape_runs;')" = 0
test "$("${compose[@]}" exec -T postgis psql -U momap -d momap_test_staging_smoke -Atc 'SELECT count(*) FROM "__EFMigrationsHistory";')" = 7
printf '%s\n' 'Compose migrations, readiness, CORS, CSRF key persistence and disabled worker passed.'
