#!/usr/bin/env bash
# Full container rehearsal against a fresh throwaway PostGIS instance.
set -euo pipefail
cd "$(dirname "$0")/.."
project="momap-staging-smoke-${GITHUB_RUN_ID:-$$}"
temp_dir=$(mktemp -d)
chmod 700 "$temp_dir"
export MOMAP_RELEASE_TAG="$project"
export MOMAP_API_PORT="${MOMAP_SMOKE_PORT:-5288}"
export MOMAP_SMOKE_TLS_PORT="${MOMAP_SMOKE_TLS_PORT:-5289}"
export MOMAP_SMOKE_TEMP_DIR="$temp_dir"
export MOMAP_ALLOWED_ORIGINS=https://public.example.test
export MOMAP_ADMIN_ORIGINS=https://admin.example.test
export MOMAP_AUTH_COOKIE_SAMESITE=None
export MOMAP_RUNTIME_ENV_FILE="$temp_dir/runtime.env"
export MOMAP_MIGRATION_ENV_FILE="$temp_dir/migration.env"
printf '%s\n' 'ConnectionStrings__Momap=Host=postgis;Port=5432;Database=momap_test_staging_smoke;Username=momap;Password=fixture-only;Search Path=momap_staging,extensions' > "$MOMAP_RUNTIME_ENV_FILE"
cp "$MOMAP_RUNTIME_ENV_FILE" "$MOMAP_MIGRATION_ENV_FILE"
openssl req -x509 -newkey rsa:2048 -nodes -days 1 -subj /CN=localhost \
  -addext 'subjectAltName=DNS:localhost' \
  -keyout "$temp_dir/local.key" -out "$temp_dir/local.crt" 2>/dev/null
openssl pkcs12 -export -in "$temp_dir/local.crt" -inkey "$temp_dir/local.key" \
  -out "$temp_dir/local.pfx" -passout pass:fixture-only
cat > "$temp_dir/postgis.yaml" <<'YAML'
services:
  api:
    environment:
      ASPNETCORE_URLS: http://+:8080;https://+:8443
      ASPNETCORE_Kestrel__Certificates__Default__Path: /run/momap-smoke/local.pfx
      ASPNETCORE_Kestrel__Certificates__Default__Password: fixture-only
    ports:
      - "127.0.0.1:${MOMAP_SMOKE_TLS_PORT}:8443"
    volumes:
      - "${MOMAP_SMOKE_TEMP_DIR}/local.pfx:/run/momap-smoke/local.pfx:ro"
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
"${compose[@]}" exec -T postgis psql -v ON_ERROR_STOP=1 -U momap -d momap_test_staging_smoke <<'SQL'
DROP EXTENSION IF EXISTS postgis_tiger_geocoder;
DROP EXTENSION IF EXISTS postgis_topology;
DROP EXTENSION postgis;
CREATE SCHEMA extensions;
CREATE EXTENSION postgis WITH SCHEMA extensions;
CREATE SCHEMA momap_staging;
SQL
"${compose[@]}" --profile migration build migrate api worker
"${compose[@]}" --profile migration run --rm --no-deps migrate
"${compose[@]}" up -d --wait --wait-timeout 120 api worker

base="http://127.0.0.1:$MOMAP_API_PORT"
https="https://localhost:$MOMAP_SMOKE_TLS_PORT"
tls=(curl --cacert "$temp_dir/local.crt")
printf '%s\n' 'Checking health and anonymous denial.'
curl -fsS "$base/health/live" | jq -e '.status == "live"'
curl -fsS "$base/health/ready" | jq -e '.status == "ready"'
curl -fsS "$base/api/v1/counties" | jq -e 'type == "object" or type == "array"' >/dev/null
curl -fsS "$base/api/v1/events" | jq -e 'type == "object" or type == "array"' >/dev/null
test "$("${tls[@]}" -sS -o /dev/null -w '%{http_code}' "$https/api/admin/session")" = 401
printf '%s\n' 'Checking staging CORS over HTTPS.'
"${tls[@]}" -fsS -X OPTIONS -H 'Origin: https://admin.example.test' \
  -H 'Access-Control-Request-Method: POST' -H 'Access-Control-Request-Headers: X-Momap-CSRF,Content-Type' \
  -D "$temp_dir/cors.headers" -o /dev/null "$https/api/admin/auth/login"
grep -qi '^access-control-allow-origin: https://admin.example.test' "$temp_dir/cors.headers"
grep -qi '^access-control-allow-credentials: true' "$temp_dir/cors.headers"
"${tls[@]}" -fsS -X OPTIONS -H 'Origin: https://public.example.test' \
  -H 'Access-Control-Request-Method: POST' -D "$temp_dir/public.headers" -o /dev/null "$https/api/admin/auth/login"
if grep -qi '^access-control-allow-origin:' "$temp_dir/public.headers"; then
  printf '%s\n' 'Public origin received admin CORS permissions.' >&2
  exit 1
fi

# Keep fixture cookie and CSRF token out of stdout and process arguments.
printf '%s\n' 'Checking Secure CSRF cookie and key persistence.'
"${tls[@]}" -fsS -D "$temp_dir/auth.headers" -o "$temp_dir/token.json" "$https/api/admin/auth/antiforgery"
grep -qi '^set-cookie: __Host-Momap-CSRF=.*;.*secure' "$temp_dir/auth.headers"
grep -qi '^set-cookie: __Host-Momap-CSRF=.*;.*samesite=none' "$temp_dir/auth.headers"
{
  awk 'tolower($1)=="set-cookie:" && $2 ~ /^__Host-Momap-CSRF=/ {sub(/;.*$/,"",$2); print "Cookie: " $2}' "$temp_dir/auth.headers"
  jq -r '"X-Momap-CSRF: " + .requestToken' "$temp_dir/token.json"
} > "$temp_dir/auth.request"
test "$(wc -l < "$temp_dir/auth.request")" -eq 2
printf '%s\n' 'Checking rollback to a recorded image and Data Protection persistence.'
original="momap/api:$MOMAP_RELEASE_TAG"
original_id=$(docker image inspect --format '{{.Id}}' "$original")
alternate="momap/api:$MOMAP_RELEASE_TAG-alternate"
mkdir "$temp_dir/empty"
printf 'FROM %s\nLABEL momap.fixture.release="alternate"\n' "$original" |
  docker build --network none -t "$alternate" -f - "$temp_dir/empty"
printf 'services:\n  api:\n    image: %s\n' "$alternate" > "$temp_dir/alternate.yaml"
alternate_compose=("${compose[@]}" -f "$temp_dir/alternate.yaml")
"${alternate_compose[@]}" up -d --wait --wait-timeout 90 --no-deps --no-build --pull never api
test "$(docker inspect --format '{{.Image}}' "$("${compose[@]}" ps -q api)")" != "$original_id"
"${compose[@]}" up -d --wait --wait-timeout 90 --no-deps --no-build --pull never api
test "$(docker inspect --format '{{.Image}}' "$("${compose[@]}" ps -q api)")" = "$original_id"
test "$("${tls[@]}" -sS -o /dev/null -w '%{http_code}' -H "@$temp_dir/auth.request" \
  -H 'Content-Type: application/json' --data '{"email":"missing@example.test","password":"fixture-only"}' \
  "$https/api/admin/auth/login")" = 401
printf '%s\n' 'Checking that migrations stayed in the staging schema and the worker ran no acquisition.'
worker_disabled=false
for attempt in {1..15}; do
  if "${compose[@]}" logs --no-color worker | grep 'Data Engine is disabled' >/dev/null; then
    worker_disabled=true
    break
  fi
  sleep 1
done
if [[ "$worker_disabled" != true ]]; then
  printf '%s\n' 'Worker did not report disabled startup.' >&2
  "${compose[@]}" ps --all worker >&2
  exit 1
fi
test "$("${compose[@]}" exec -T postgis psql -U momap -d momap_test_staging_smoke -Atc 'SELECT count(*) FROM momap_staging.scrape_runs;')" = 0
test "$("${compose[@]}" exec -T postgis psql -U momap -d momap_test_staging_smoke -Atc 'SELECT count(*) FROM momap_staging."__EFMigrationsHistory";')" = 7
test "$("${compose[@]}" exec -T postgis psql -U momap -d momap_test_staging_smoke -Atc "SELECT to_regclass('public.admin_sessions') IS NULL;")" = t
printf '%s\n' 'Checking interactive first-admin provisioning in the fixture database.'
python3 - "${compose[@]}" <<'PY'
import os
import pty
import secrets
import select
import subprocess
import sys
import time

master, terminal = pty.openpty()
command = sys.argv[1:] + [
    "run", "--rm", "--no-deps", "--pull", "never", "worker",
    "provision-admin", "--email", "rc1-bootstrap@example.test", "--confirm-email-verified",
]
process = subprocess.Popen(command, stdin=terminal, stdout=terminal, stderr=terminal)
os.close(terminal)
password = "Aa1!" + secrets.token_urlsafe(27)
pending = b""
try:
    for prompt, answer in [
        (b"New administrator password: ", password),
        (b"Confirm password: ", password),
        (b"Type BOOTSTRAP", "BOOTSTRAP"),
    ]:
        deadline = time.monotonic() + 30
        while prompt not in pending and time.monotonic() < deadline:
            if select.select([master], [], [], 0.1)[0]:
                pending += os.read(master, 4096)
        if prompt not in pending:
            raise SystemExit("The fixture admin provisioning prompt did not arrive.")
        pending = pending.split(prompt, 1)[1]
        time.sleep(0.2)
        os.write(master, answer.encode() + b"\r")
    if process.wait(timeout=45) != 0:
        raise SystemExit("Fixture admin provisioning failed.")
finally:
    if process.poll() is None:
        process.kill()
        process.wait()
    os.close(master)
PY
test "$("${compose[@]}" exec -T postgis psql -U momap -d momap_test_staging_smoke -Atc \
  "SELECT count(*) FROM momap_staging.users WHERE normalized_email = 'RC1-BOOTSTRAP@EXAMPLE.TEST';")" = 1
printf '%s\n' 'Compose migrations, readiness, CORS, CSRF key persistence, disabled worker and first-admin provisioning passed.'
