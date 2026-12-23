# RC1 FORPSI owner checklist

Reviewed application: `8f9eebe2ff69bd638cb8d76fe98d9b62e850bcf0` on PR #28. Use this follow-up checkout for the files in `ops/staging`; use the reviewed application checkout for Compose and image builds. The rehearsal found two defects in the original application: concurrent candidate inbox replay and failure to provision the first admin. Keep ingress closed until the owner reviews the follow-up application SHA and repeats the image, schema and ingress gates against it. The commands below pin the original RC1 for baseline rehearsal. For deployment, substitute the full owner-reviewed follow-up SHA in both the shell and Compose environment.

| Gate | Evidence |
| --- | --- |
| RC1 checkout, CI and Compose | **PASS.** Exact PR #28 head and all five original checks verified. |
| PostgreSQL 17 / PostGIS 3.3.7 | **PASS locally.** PostgreSQL 17.12 and unmodified upstream PostGIS 3.3.7, with core PostGIS in `extensions`. Seven EF migrations and 30 relations in `momap_staging`. Legacy Identity ID and backfill preserved. EOV point longitude 19.047452. |
| Backup and recovery | **PASS locally.** Encrypted a synthetic app-schema backup with age, verified the archive checksum, restored it into a separate database, reapplied ACLs, matched source and restored data fingerprints, and ran the API using the restricted runtime login. |
| Ingress and browser contract | **PASS locally on the follow-up.** Nginx enforced the expected CORS and forwarded headers. The restored API issued Secure SameSite=Lax CSRF cookies, enforced CSRF and MFA, and supported the interactive first-admin flow. Cloudflare Access, deployment aliases and authenticated owner browser checks **NOT_RUN**. |
| Managed Supabase and VPS | **NOT_RUN.** The owner must use an approved staging target and exercise TLS, role membership, provider permissions, restore and host ingress there. |

## 1. Prepare accounts and database

- [ ] Approve the target staging project, change window and recovery operator. Confirm this project is separate from production. Keep PostgreSQL off the VPS and allow ingress only to the API tunnel. Use the provider's direct TLS endpoint where it is reachable. A session pooler requires separate verification of role identity, session locks and search path. Do not use the transaction pooler.
- [ ] Obtain distinct migration and runtime login passwords, the Supabase CA if required, an age backup recipient and separately stored recovery identity, server-side Cloudflare Tunnel credentials, and an operator-verified admin email. Keep credentials, TLS client configuration and admin recovery codes out of Git and shell history.
- [ ] Install PostgreSQL **17** client tools and age on an owner-controlled operator host. Create mode-0600 libpq service and password files using the provider host, database and `sslmode=verify-full`. Include `sslrootcert` when needed. Use service names `momap_owner`, `momap_migrate`, `momap_runtime`, `momap_restore_owner` and `momap_restore`. The two restore services must target a distinct disposable database with direct connections and fresh roles; do not point them at the live project. Use `psql -X` for all commands.
- [ ] Confirm PostGIS is preinstalled at 3.3.7 and record its schema. Keep `momap_staging` outside Supabase Data API exposed schemas. The live owner must be authorized to create roles, own the staging schema via the migration role, and grant usage on the existing PostGIS schema. The scripts intentionally stop on pre-existing role/schema names so they cannot silently adopt them.

```bash
set -euo pipefail
umask 077
export PGSERVICEFILE=/opt/momap/private/pg_service.conf
export PGPASSFILE=/opt/momap/private/pgpass
OPS=/opt/momap/rc1-ops/ops/staging  # Checked-out follow-up files
psql -X -v ON_ERROR_STOP=1 'service=momap_owner' <<'SQL'
SELECT current_database(), current_user, current_setting('server_version');
SELECT e.extname, e.extversion, n.nspname
FROM pg_extension AS e JOIN pg_namespace AS n ON n.oid = e.extnamespace
WHERE e.extname = 'postgis';
SQL
# Run this write only after the owner has approved the staging target and role changes.
psql -X 'service=momap_owner' -f "$OPS/bootstrap.sql"
psql -X -v ON_ERROR_STOP=1 'service=momap_owner'
```

In the interactive session, set passwords with `\password momap_staging_migrate` and `\password momap_staging_runtime` and then enable login. Passwords never appear in the command text.

```sql
ALTER ROLE momap_staging_migrate LOGIN;
ALTER ROLE momap_staging_runtime LOGIN;
```

From both logins verify `SELECT current_user, current_schema(), current_schemas(false), PostGIS_Lib_Version();`. Expected first schemas are `momap_staging` and the observed PostGIS schema, typically `extensions`. Repeat using the actual container connection settings before serving traffic. Avoid `public` fallback. On a pooler that rejects startup search paths, use the configured per-database role defaults only after proving the effective path on a fresh pooled connection. Use a disposable copy to prove that the migration login cannot write outside its schema and that the runtime login cannot create objects in it. Review unrelated `public` grants separately if the staging project is shared.

## 2. Verify a backup by restoring it

- [ ] Close ingress and pause any staging writers while fingerprinting. Provision the disposable restore database with PostGIS **3.3.7** in the same schema and give its local migration login usage on that schema. Provide the expected Supabase web-role names there so the SQL can test denial. Leave `momap_staging` absent before restore, and temporarily grant the disposable migration login CREATE on that database only. Do not grant CREATE on the application database to run the restore.
- [ ] For an empty first deployment, verify an empty staging-schema restore, then run all seven migrations on the disposable target. For a populated target, restore the pre-change backup and rehearse the pending migrations. Keep a second verified post-migration backup. Also retain the provider backup when the project contains objects outside the application schema.

```bash
backup="/opt/momap/backups/momap-staging-$(date -u +%Y%m%dT%H%M%SZ).dump.age"
pg_dump --dbname='service=momap_migrate' --format=custom --schema=momap_staging --no-acl |
  age -r "$AGE_RECIPIENT" -o "$backup"
sha256sum "$backup" > "$backup.sha256"
sha256sum -c "$backup.sha256"

age -d -i "$AGE_RESTORE_IDENTITY" "$backup" |
  pg_restore --dbname='service=momap_restore' --exit-on-error --single-transaction --no-owner --no-acl
psql -X -qAt 'service=momap_migrate' -f "$OPS/fingerprint.sql" | sha256sum > "$backup.source.sha256"
psql -X -qAt 'service=momap_restore' -f "$OPS/fingerprint.sql" | sha256sum > "$backup.restored.sha256"
cmp "$backup.source.sha256" "$backup.restored.sha256"
```

Expected output includes `OK` from checksum verification and exit 0 from restore and `cmp`. Revoke the temporary CREATE grant using the disposable owner service. After a restore containing all migrations, run `grant-runtime.sql` as its migration login, then `verify.sql`. On an earlier restore, first rehearse the pending migrations, then run both scripts. Confirm all 30 relations, matching seven migration IDs, the preserved UUID and normalized email for a synthetic pre-Identity user, and the same EOV geometry round trip. Run the API on the restored database with the restricted runtime login and check both health endpoints and a synthetic geography read. The data stream used for fingerprinting goes directly to `sha256sum`; keep it out of console and CI logs.

## 3. Build, record image IDs and stage the release

```bash
export RC1_SHA=8f9eebe2ff69bd638cb8d76fe98d9b62e850bcf0
test "$(hostname -s)" = momap-vps-01
docker version --format '{{.Server.Version}}'
docker compose version
df -h /opt/momap
free -h
git clone --no-checkout https://github.com/orig9511/magyarorszag-felfedezo.git "/opt/momap/releases/$RC1_SHA"
cd "/opt/momap/releases/$RC1_SHA"
git checkout --detach "$RC1_SHA"
test "$(git rev-parse HEAD)" = "$RC1_SHA"
test -z "$(git status --porcelain)"
```

Use the existing operational directories. Create a per-release environment file at `/opt/momap/private/$RC1_SHA.compose.env` with mode 0600. Insert the exact full SHA and paths in the owner editor.

```dotenv
MOMAP_RELEASE_TAG=8f9eebe2ff69bd638cb8d76fe98d9b62e850bcf0
MOMAP_RUNTIME_ENV_FILE=/opt/momap/private/runtime.env
MOMAP_MIGRATION_ENV_FILE=/opt/momap/private/migrate.env
MOMAP_API_PORT=5278
MOMAP_ALLOWED_ORIGINS=https://momap.online
MOMAP_ADMIN_ORIGINS=https://admin.momap.online
MOMAP_AUTH_COOKIE_SAMESITE=Lax
MOMAP_TRUST_FORWARDED_HEADERS=false
MOMAP_FORWARDED_PROXY=
```

Write `ConnectionStrings__Momap` in each separate mode-0600 service file. The required Npgsql fields are host, port, database, the corresponding username and password, `SSL Mode=VerifyFull` and the verified search path. Use Compose single quotes around the full value to prevent dollar interpolation, and use Npgsql connection-string quoting when the password contains delimiters. If a separate CA is required, mount the CA file read-only at the same container path for API, worker and migrate via a private Compose override and set `Root Certificate` to that path. The default container trust store is sufficient only if it validates the actual provider chain and hostname. Confirm `config --quiet`; expanded Compose configuration or container inspection would print credentials.

If needed, save this CA override as `/opt/momap/private/ca.override.yaml` and set `Root Certificate=/run/momap/supabase-ca.crt` in both connection strings.

```yaml
x-momap-ca: &momap-ca /opt/momap/private/supabase-ca.crt:/run/momap/supabase-ca.crt:ro
services:
  api:
    volumes: [*momap-ca]
  worker:
    volumes: [*momap-ca]
  migrate:
    volumes: [*momap-ca]
```

```bash
cd "/opt/momap/releases/$RC1_SHA"
stack=(docker compose --env-file "/opt/momap/private/$RC1_SHA.compose.env" -p momap-staging -f compose.staging.yaml)
# Append -f /opt/momap/private/ca.override.yaml to stack if the provider needs a dedicated CA.
"${stack[@]}" config --quiet
mkdir -p "/opt/momap/private/evidence/$RC1_SHA"
image_record="/opt/momap/private/evidence/$RC1_SHA/images.tsv"
test ! -e "$image_record"
for service in migrate api worker; do
  # Build serially on 2 vCPU/4 GB. Stop and use an approved build host if storage or memory is insufficient.
  "${stack[@]}" --profile migration build "$service"
done
for service in migrate api worker; do
  tag="momap/$service:$RC1_SHA"
  printf '%s %s\n' "$tag" "$(docker image inspect "$tag" --format '{{.Id}}')"
done > "$image_record"
```

The Dockerfiles use mutable .NET base tags. A source SHA identifies the code; the recorded image IDs identify the actual built release. Never rebuild a retained release tag in place. If building off-VPS, import an approved image archive with a verified checksum and verify the image IDs on the VPS. Retain the old image IDs, per-release environment and an encrypted Data Protection volume backup.

```bash
while read -r tag image_id; do
  test "$(docker image inspect "$tag" --format '{{.Id}}')" = "$image_id"
done < "$image_record"
# Hold ingress closed. Proceed only after explicit migration approval and verified recovery.
"${stack[@]}" --profile migration run --rm --no-deps --pull never migrate
psql -X 'service=momap_migrate' -f "$OPS/grant-runtime.sql"
psql -X 'service=momap_migrate' -f "$OPS/verify.sql"
"${stack[@]}" up -d --wait --wait-timeout 120 --no-build --pull never api
curl -fsS http://127.0.0.1:5278/health/live
curl -fsS http://127.0.0.1:5278/health/ready
ss -H -ltn 'sport = :5278' # Expected loopback only
```

Expected health bodies are `{"status":"live"}` and `{"status":"ready"}`. Keep the staging ingress closed if either check fails.

The smallest deployment keeps the worker stopped. RC1 independently disables worker execution, outbound scraping and fixtures in Compose. If a first admin is needed, run the worker image interactively as an explicit provisioning command. The one-off Compose invocation loads the migration-role secret file for this container and inherits any CA override from the stack. The runtime login has no user or role bootstrap permissions.

```bash
MOMAP_RUNTIME_ENV_FILE=/opt/momap/private/migrate.env \
  "${stack[@]}" run --rm --no-deps --pull never worker \
  provision-admin --email "$VERIFIED_ADMIN_EMAIL" --confirm-email-verified
```

## 4. Route through Cloudflare and verify admin

- [ ] Keep Nginx on host loopback port 5279 upstream of Compose on 5278. Install `ops/staging/nginx-origin.conf` in the owner's Nginx HTTP configuration, run `sudo nginx -t`, and reload only after approval. Nginx supplies the trusted HTTPS scheme and one client IP derived from Cloudflare's edge header. Both loopback listeners assume trusted local processes, and the tunnel must be the only public ingress. No untrusted Worker route may rewrite the connecting-IP header for this hostname.
- [ ] Determine the API's actual TCP peer for the Nginx request. The Compose network gateway is a candidate, as reported by `docker inspect --format '{{range .NetworkSettings.Networks}}{{.Gateway}}{{end}}' "$("${stack[@]}" ps -q api)"`. Verify with the request path and exact-IP configuration before opening ingress. Set that single peer as `MOMAP_FORWARDED_PROXY` and `MOMAP_TRUST_FORWARDED_HEADERS=true` in the release environment. Recreate API with the verified image. A Secure CSRF cookie from port 5279 proves the scheme was accepted by the application. Confirm rate-limit client attribution with two owner-controlled clients. Re-evaluate the exact peer if the Compose bridge is recreated.
- [ ] In the existing host cloudflared tunnel add the ingress entry below before the existing catch-all. Keep existing routes, tunnel credentials and DNS administration under owner control. For locally managed tunnels, validate with `cloudflared tunnel --config /etc/cloudflared/config.yml ingress validate` and `cloudflared tunnel --config /etc/cloudflared/config.yml ingress rule https://api.momap.online/health/live`. For remotely managed tunnels, use the equivalent dashboard route. Point only the API hostname at this tunnel.

```yaml
- hostname: api.momap.online
  service: http://127.0.0.1:5279
  originRequest:
    httpHostHeader: api.momap.online
```

- [ ] Build each Pages artifact with `scripts/build-staging-pages.sh frontend https://api.momap.online` and `scripts/build-staging-pages.sh admin https://api.momap.online`. Deploy to the existing public and admin projects after approval. Protect `admin.momap.online` and every reachable admin deployment alias with Access, or disable those aliases. Never store Cloudflare or database secrets in Pages runtime config. Exclude API auth routes from caching.
- [ ] Scope a separate Access policy to `api.momap.online/api/admin` and all descendant paths. Keep public API routes public. If a browser does not have an API-host Access session, open the protected API session URL in a top-level tab to complete Access before testing cross-origin admin calls. For admin preflights, use Access's explicit CORS response for `https://admin.momap.online`, credentials, methods GET/POST/PUT and headers Content-Type and X-Momap-CSRF. Alternatively forward only OPTIONS to the origin and use RC1's exact CORS policy. Verify that unauthenticated GET/POST still require Access. If policy cannot enforce these boundaries, keep ingress closed until the owner sets up a same-origin protected API proxy.
- [ ] Using a clean browser profile, test denial on admin aliases, Access sign-in, API Access, app login, MFA enrollment or challenge, and logout/revocation. The two HTTPS subdomains are same-site and cross-origin. The admin app sends credentials; RC1's exact admin CORS and host-only Secure, HttpOnly, SameSite=Lax cookies remain required. Confirm a preflight from `momap.online` receives no admin CORS grant, a write with missing CSRF gets 400 after Access, an unauthenticated app session gets 401, and a password-only session cannot read MFA-protected data. Test that an Access denial cannot be bypassed via a Pages alias or direct origin.

```bash
# Loopback check after configuring the exact trusted peer and recreating the API.
headers=$(mktemp /opt/momap/private/headers.XXXXXX)
curl -fsS -D "$headers" -o /dev/null http://127.0.0.1:5279/api/admin/auth/antiforgery
grep -Eiq '^set-cookie: __Host-Momap-CSRF=.*;.*secure' "$headers"
grep -Eiq '^set-cookie: __Host-Momap-CSRF=.*;.*samesite=lax' "$headers"
rm -f -- "$headers"
curl -fsS https://api.momap.online/health/live
curl -sS -X OPTIONS -H 'Origin: https://admin.momap.online' \
  -H 'Access-Control-Request-Method: POST' -H 'Access-Control-Request-Headers: Content-Type,X-Momap-CSRF' \
  -D - -o /dev/null https://api.momap.online/api/admin/auth/login |
  grep -Ei '^HTTP/|^access-control-allow-(origin|credentials):'
```

The edge preflight must return a successful HTTP status, the exact admin origin and credentials allowed. Repeat with the public origin and expect no admin CORS grant.

## 5. Roll back safely

- [ ] Close ingress. For a first deployment stop the Compose API and worker, leaving the database, images and Data Protection volume intact. For a previous deployment first verify that its images can read the migrated schema and match its recorded image IDs. Then run its retained Compose file with its private per-release environment using the same `-p momap-staging` and `up -d --wait --no-build --pull never api`. Verify health, login and snapshot reads before restoring ingress.
- [ ] For schema incompatibility, prefer a reviewed forward fix or owner-approved recovery into a separate verified restored database and switch endpoints. Never apply automatic down migrations or remove the Data Protection volume. Preserve an encrypted volume backup while the API is quiesced; losing its keys invalidates existing cookies and CSRF tokens.

```bash
# First-deployment rollback after closing ingress.
"${stack[@]}" stop api worker
# Previous-release rollback after validating its recorded IDs and database compatibility.
cd "/opt/momap/releases/$PREVIOUS_SHA"
docker compose --env-file "/opt/momap/private/$PREVIOUS_SHA.compose.env" \
  -p momap-staging -f compose.staging.yaml up -d --wait --no-build --pull never api
```

## Deployment audit notes

| Surface | Audit |
| --- | --- |
| Runtime configuration | API fixes Production, HTTP 8080 inside its container and loopback on the host. Compose sets CORS, cookies, Data Protection and forwarded-header policy. HTTPS terminates at the edge; internal HTTPS redirection stays off. Only service connection settings belong in private env files. |
| Worker and migrator | The worker uses the ASP.NET shared runtime for Identity. Compose disables its data processing, live network and fixture mode, and sets pilot-only as an additional bound. Migrator uses a separate SDK image, locked restore and explicit migration profile. API and worker never receive its secret file during routine operation. |
| Health and volumes | Dockerfile liveness and Compose readiness have separate roles. Readiness requires a working database and up-to-date EF migrations. The sole persistent Compose volume holds Data Protection keys. Run backups and restore drills as operator-only procedures. |
| Schema | Npgsql uses unqualified EF mappings and migration history. The effective search path puts the private schema first. All seven migrations resolve geometry functions from the extension schema. The scripts deliberately use no future-table grants; repeat the runtime grant audit when schema changes. |

The detailed test evidence is in [the exact-version rehearsal record](STAGING-RC1-REHEARSAL.md). The original Compose specification and its smoke results remain reviewable in [PR #28](https://github.com/orig9511/magyarorszag-felfedezo/pull/28).
