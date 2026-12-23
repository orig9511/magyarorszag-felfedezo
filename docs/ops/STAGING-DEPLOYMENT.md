# MOMAP staging deployment

Deploy the reviewed PR #29 application at `8b219bec577a3cd9bfbb8a828ebb176d2eee5d2e`. Use the separate deployment automation checkout for the scripts below. This procedure is for `momap-vps-01` and the three `momap.online` hostnames. Reserve `momap.hu` for production. The application uses the existing Supabase staging database and Cloudflare services.

## 1. Prepare the host and release

Actions builds and tests the release. The owner deploys from an interactive SSH session with an existing key. This flow needs no SSH key in GitHub, self-hosted runner, or unattended production workflow. Keep SSH restricted to your existing administration path and leave UFW and Fail2Ban enabled. There is no public database, Docker API, Nginx origin port or API container port in this setup.

Budget roughly 2 vCPU and 4 GB RAM for serial builds. Start with about 12 GB free for a new build, retained images and backup staging, and record actual usage. Keep the prior verified release and volume. If local builds are too large, use a trusted owner-controlled build host and verify image IDs after transferring reviewed archives.

```bash
set -euo pipefail
umask 077
export MOMAP_ROOT=/opt/momap
SHA=8b219bec577a3cd9bfbb8a828ebb176d2eee5d2e
test "$(hostname -s)" = momap-vps-01
docker context inspect --format '{{.Endpoints.docker.Host}}' "$(docker context show)"
docker version --format '{{.Server.Version}}'
docker compose version
free -h
df -h "$MOMAP_ROOT"

# Fetch the automation separately. Substitute its reviewed full commit.
AUTOMATION_SHA=REVIEWED_AUTOMATION_SHA
git clone --no-checkout https://github.com/orig9511/magyarorszag-felfedezo.git "$MOMAP_ROOT/staging-automation"
git -C "$MOMAP_ROOT/staging-automation" checkout --detach "$AUTOMATION_SHA"
test "$(git -C "$MOMAP_ROOT/staging-automation" rev-parse HEAD)" = "$AUTOMATION_SHA"
OPS="$MOMAP_ROOT/staging-automation/ops/staging"
"$OPS/release.sh" --dry-run checkout "$SHA"
"$OPS/release.sh" checkout "$SHA"
```

Confirm the Docker endpoint is a local Unix socket. The owner account must own the mode-0700 private directory and existing deployment directories. Keep the authoritative reviewed checkout untouched. The release script refuses a dirty checkout or mismatched remote.

## 2. Establish staging database access

Use PostgreSQL **17**, PostGIS **3.3.7**, and PostgreSQL 17 client tools alongside `age`, Docker with Compose, Git, curl, Bash, GNU coreutils, flock and Python 3. Use the provider's direct hostname on 5432 when reachable. From the VPS test that hostname with the actual client. If the direct endpoint lacks reachable IPv6, test the dashboard's **session** pooler hostname on 5432 instead. Use the supplied role-plus-project-reference username if the provider requires it. Both logins must use the same path to the same staging database. The transaction pooler is unsuitable for EF advisory locks and session settings.

Create the schema and logins only after owner approval on the staging project. Use `ops/staging/bootstrap.sql` as the database owner. It validates PostgreSQL/PostGIS before writing and creates the private schema with separate migration and application roles. Set passwords interactively with `\password momap_staging_migrate` and `\password momap_staging_runtime`, then enable LOGIN on the two roles. Use distinct generated passwords, for example generated hex values. Leave `momap_staging` outside Supabase Data API exposed schemas. The Web roles must lack schema and table grants.

Create mode-0600 `/opt/momap/private/pg_service.conf` and `pgpass`. Configure libpq service entries `momap_migrate`, `momap_runtime` and `momap_restore`. The latter must identify a designated disposable `momap_test_*` or `momap_restore_*` database distinct from the source.

```ini
[momap_migrate]
host=PROVIDER_TLS_HOSTNAME
port=5432
dbname=STAGING_DATABASE
user=momap_staging_migrate
sslmode=verify-full
sslrootcert=/opt/momap/private/supabase-ca.crt
```

Set `momap_runtime` to the same host, port and database with the runtime role. Point `momap_restore` at the disposable target with a migration role and its matching root certificate. If the platform uses a public CA, configure libpq with the correct already-trusted bundle. Store the provider CA in `/opt/momap/private/supabase-ca.crt` only if the containers require an additional CA. The automation mounts that file read-only when present. Its container path is `/run/momap/supabase-ca.crt`. When the file is absent, omit the Npgsql Root Certificate entry.

Create mode-0600 `runtime.env` and `migration.env` inside `/opt/momap/private`. Each has exactly one entry. Replace the placeholders with the appropriate runtime or migration username and password. Keep the single quotes so Compose preserves literal dollar signs. The validator expects generated passwords without apostrophes, backslashes or semicolon delimiters.

```dotenv
ConnectionStrings__Momap='Host=PROVIDER_TLS_HOSTNAME;Port=5432;Database=STAGING_DATABASE;Username=momap_staging_runtime;Password=GENERATED_PASSWORD;SSL Mode=VerifyFull;Search Path=momap_staging,extensions;Root Certificate=/run/momap/supabase-ca.crt'
```

Use the actual extension schema after `momap_staging` when it differs from `extensions`. Create the release settings file `/opt/momap/private/8b219bec577a3cd9bfbb8a828ebb176d2eee5d2e.compose.env` with mode 0600:

```dotenv
MOMAP_RELEASE_TAG=8b219bec577a3cd9bfbb8a828ebb176d2eee5d2e
MOMAP_RUNTIME_ENV_FILE=/opt/momap/private/runtime.env
MOMAP_MIGRATION_ENV_FILE=/opt/momap/private/migration.env
MOMAP_API_PORT=5278
MOMAP_ALLOWED_ORIGINS=https://momap.online
MOMAP_ADMIN_ORIGINS=https://admin.momap.online
MOMAP_AUTH_COOKIE_SAMESITE=Lax
MOMAP_TRUST_FORWARDED_HEADERS=false
MOMAP_FORWARDED_PROXY=
```

```bash
"$OPS/release.sh" preflight "$SHA"
"$OPS/release.sh" db-check "$SHA"
"$OPS/release.sh" --dry-run build "$SHA"
"$OPS/release.sh" build "$SHA"
"$OPS/release.sh" model "$SHA"
```

Expected results are `PASS checkout and Compose policy`, the verified schema and PostGIS version for both logins, and `PASS EF snapshot matches the model`. Investigate unreachable IPv6, DNS, a provider certificate mismatch or unsupported pooler settings before continuing. Use the effective private search path and exact role in a fresh pooler session. The health-gated start and rollback verify the actual container image ID against the write-once image record. Docker base tags may update, so do not substitute a newly rebuilt image for an old recorded release.

## 3. Back up, verify recovery, then migrate

Keep ingress closed and quiesce application writers. Prepare the disposable restore database with PostGIS **3.3.7** in the same extension schema, the migration login and temporary database CREATE permission on that disposable database. Leave `momap_staging` absent there. Do not grant the migration role database CREATE on the source.

Put the authorized age public recipient in `/opt/momap/private/age-recipient.txt`. Keep the recovery identity off-host until needed, and supply its owner-owned mode-0600 path as `MOMAP_AGE_IDENTITY` during the restore drill. The backup script writes encrypted data only, checks input integrity, restores in a single transaction and compares content and sequence fingerprints. Retain the encrypted archive, its checksum and a separate verified provider backup. The private schema backup does not cover other Supabase objects or API key storage.

Before deciding on a live migration, use the reviewed migrator image with the disposable copy's private connection configuration and rehearse every pending migration there. For an existing pre-Identity database, check that status and normalized email values fit the narrowed columns before applying the last migration. Verify the upgraded disposable database and the rollback decision before approving the staging source.

```bash
"$OPS/release.sh" quiesce "$SHA"
LABEL="pre-migrate-$(date -u +%Y%m%dT%H%M%SZ)"
"$OPS/backup.sh" --dry-run create "$SHA" "$LABEL"
"$OPS/backup.sh" create "$SHA" "$LABEL"
"$OPS/backup.sh" restore "$SHA" "$LABEL" --approve-disposable-restore
"$OPS/backup.sh" check "$SHA"

# Run only after approving this exact SHA and confirming the restore proof.
"$OPS/release.sh" migrate "$SHA" --approve="$SHA"
"$OPS/release.sh" db-grant "$SHA" --approve="$SHA"
"$OPS/release.sh" db-verify "$SHA"
"$OPS/release.sh" start "$SHA"
"$OPS/release.sh" status "$SHA"
```

Expected recovery output is `PASS archive restored to disposable target and fingerprint matched`. The migration gate also requires writers stopped, a matching current source fingerprint, an exact-version TLS connection, a known prefix of the reviewed migration history and no EF model drift. If the source changed after backup, use a new backup label and a new empty disposable restore database. The verification SQL requires all seven IDs and 30 expected relations in the private schema with restricted grants. Both `/health/live` and `/health/ready` must succeed before the current release marker advances.

The worker stays stopped on first deployment and rollback. `worker-start` and `worker-stop` are owner operations. Even when started, staging overrides keep acquisition, network fetch and fixtures disabled. There is no paid AI activation. Keep synthetic ingestion tests in the isolated integration suite.

### First-admin setup

From the reviewed application checkout, invoke the provisioner interactively. The provisioning container gets the migration credential temporarily. The API keeps its restricted runtime credential.

```bash
cd "$MOMAP_ROOT/releases/$SHA"
stack=(docker compose --project-name momap-staging --env-file "$MOMAP_ROOT/private/$SHA.compose.env" -f compose.staging.yaml)
if [[ -f $MOMAP_ROOT/private/supabase-ca.crt ]]; then
  export MOMAP_CA_FILE="$MOMAP_ROOT/private/supabase-ca.crt"
  stack+=(-f "$OPS/compose.ca.yaml")
fi
MOMAP_RUNTIME_ENV_FILE="$MOMAP_ROOT/private/migration.env" \
  "${stack[@]}" run --rm --no-deps --pull never worker \
  provision-admin --email "$VERIFIED_ADMIN_EMAIL" --confirm-email-verified
```

Use the operator's verified email and the interactive password prompt. Do not store App MFA recovery codes in Git, Pages, logs or terminal history.

## 4. Set up Cloudflare ingress and browser security

These steps require owner approval. Leave DNS for `momap.hu` untouched.

1. Install Nginx and the signed cloudflared package on the VPS from Ubuntu and Cloudflare's official repositories. Install `ops/staging/nginx-origin.conf` into the existing Nginx HTTP configuration. Check `sudo nginx -t`, then reload. Use `ss -H -ltn 'sport = :5278 or sport = :5279'` to verify both listen solely on loopback. Keep the host-local origin reserved for trusted processes.
2. In Zero Trust, open **Networks → Tunnels** (also shown as **Connectors → Cloudflare Tunnels**). Create or select the staging tunnel for the VPS. For a dashboard-managed tunnel, use the Linux installation/service command displayed by Cloudflare in a private owner terminal. Treat its token as an infrastructure secret. Remove the command from history and keep the systemd credential owner-controlled. Verify `sudo systemctl is-active cloudflared` and a healthy connector in the dashboard. For a locally managed tunnel, merge the route in `ops/staging/tunnel-ingress.yaml` before the existing catch-all, set the credential file in private configuration, run `cloudflared tunnel --config /etc/cloudflared/config.yml ingress validate`, and activate with `sudo cloudflared --config /etc/cloudflared/config.yml service install`. If already installed, reload the existing unit instead.
3. Under the staging tunnel's **Published application routes/Public Hostnames**, add `api.momap.online` as HTTP service `127.0.0.1:5279`. Set HTTP Host Header to `api.momap.online`. Verify the DNS tunnel record and HTTPS. Nginx sets the forwarded scheme and replaces incoming X-Forwarded-For with the Cloudflare client address. No public host route should reach port 5278 or 5279.
4. Identify the API container's actual Nginx peer. The Compose gateway is a candidate, which can be read with `docker inspect --format '{{range .NetworkSettings.Networks}}{{.Gateway}}{{end}}' "$("${stack[@]}" ps -q api)"`. Set `MOMAP_FORWARDED_PROXY` to the single verified peer and `MOMAP_TRUST_FORWARDED_HEADERS=true`. Re-run preflight and `start` to recreate the API. Check a loopback request through Nginx returns a Secure, HttpOnly, SameSite=Lax CSRF cookie without printing its value. Confirm the application attributes auth attempts to two distinct owner-controlled edge clients. If it sees only the proxy IP, keep ingress closed until the peer and forwarded address are correct.
5. In **Workers & Pages → Pages project → Custom domains**, add `momap.online` to `momap-frontend` and `admin.momap.online` to `momap-admin`. Set the build command from the repo root to `scripts/build-staging-pages.sh frontend https://api.momap.online` or `scripts/build-staging-pages.sh admin https://api.momap.online`, with output `apps/frontend/dist/browser` or `apps/admin/dist/browser` respectively. Use Node 22. The builder emits public runtime configuration plus `_redirects` and `_headers`. Verify deep links before going online. No browser secrets are needed.
6. In **Zero Trust → Access → Applications**, add self-hosted apps for `admin.momap.online` and `api.momap.online/api/admin`, including descendants. Allow only the owner's verified identity with the approved MFA policy. Keep public API routes public. Enable Pages preview Access protection and inventory the project's production, branch and deployment aliases. Protect or disable every reachable admin alias, including the project `pages.dev` hostname. Test anonymously with a clean browser. If any alias still serves admin assets without Access, stop. A redirect on the custom hostname alone is insufficient.
7. For the API admin Access application, allow credentialed OPTIONS from exactly `https://admin.momap.online` for GET/POST/PUT and Content-Type/X-Momap-CSRF. Either configure the Access preflight response or forward only OPTIONS to the application. Test Access denial for actual requests without an active session. Use a top-level visit to the API admin session route to complete Access if the API host has no Access session. In **Rules → Cache Rules**, bypass caching for the API admin route and all descendants, and for health endpoints. Do not add a cache override that stores credentialed responses.
8. Test the public site, direct geography and event reads, admin alias denial, admin Access, password-only denial, app MFA enrollment/login, CSRF rejection, logout and session revocation. Check host-only Secure, HttpOnly, SameSite=Lax cookies. An authorized admin preflight must return the exact origin and credential permission. The public origin must receive no admin CORS grant. Close ingress on failures.

[Cloudflare Tunnel installation](https://developers.cloudflare.com/cloudflare-one/networks/connectors/cloudflare-tunnel/downloads/) · [Pages custom domains](https://developers.cloudflare.com/pages/configuration/custom-domains/) · [Access CORS](https://developers.cloudflare.com/cloudflare-one/access-controls/applications/http-apps/authorization-cookie/cors/)

## 5. Operate, recover, and make the GO decision

```bash
"$OPS/release.sh" status "$SHA"
"$OPS/release.sh" worker-stop "$SHA"
# With ingress closed and a separately verified schema-compatible previous release:
"$OPS/release.sh" --dry-run rollback "$PREVIOUS_SHA"
"$OPS/release.sh" rollback "$PREVIOUS_SHA" --approve="$PREVIOUS_SHA"
```

Rollback reuses the recorded images and the same Compose project and Data Protection volume. It checks private schema compatibility against the seven reviewed migrations, then records the restored release only when the API passes both health checks. After a failed start, use the SHA in `private/active-release` as the last healthy rollback target even if the running container already changed. If no earlier release exists, keep ingress closed and use `quiesce`. If an older app version cannot use the migrated schema, use an approved forward fix or verified recovery into a separate database. Never run down migrations automatically. Quiesce before separately backing up the Data Protection volume, store that backup encrypted and preserve its keys across restarts.

| Exit | Meaning and recovery |
| --- | --- |
| 2 | Invalid command, SHA or argument. Use `--help`. |
| 3 | Missing prerequisite, invalid private env file, incompatible config or mismatch between libpq and Compose settings. Correct inputs and run preflight again. |
| 4 | An operational step failed, including Docker, network, schema or health. Detailed service output is suppressed where it could contain secrets. Investigate on the private owner host and keep ingress closed. |
| 5 | Safety gate refused the operation. Check approval, concurrent or running writers, recorded images and verified recovery. Do not bypass the gate. |

- [ ] **GO only after** the reviewed SHA and digests, exact managed Supabase TLS/version/ACLs, disposable restore, all migrations, and health checks pass on the owner environment.
- [ ] Verify live DNS/TLS, tunnel, protected Pages aliases, API Access, CORS, cookies, CSRF, MFA and revocation without changing production.
- [ ] Retain a previous compatible release and encrypted recoveries. Record owner approval before opening staging ingress.
- [ ] **NO-GO** if any required owner gate is unknown or failed, or if any reachable admin route is unprotected. Do not interpret fixture or CI success as live deployment evidence.

[Exact-version application rehearsal](../STAGING-RC1-REHEARSAL.md)

## Verification record

| Environment | Result |
| --- | --- |
| Local automation | **PASS.** `tests/staging-automation.sh` used actual Compose rendering and a simulated engine to check missing and over-readable secrets, unavailable Docker, dry-run, approval, serial builds, immutable image IDs, failed health and rollback marker preservation. |
| Disposable PostgreSQL 17.12 / PostGIS 3.3.7 | **PASS.** Verified certificate TLS, upgraded six migrations to seven with a legacy Identity fixture, ran fresh-schema tests, encrypted and restored via the new CLI, verified the receipt, and rejected backup overwrite and nonempty restore. All 112 .NET tests passed, including synthetic event publication and viewport visibility. |
| Original reviewed application | **PASS in the earlier isolated rehearsal.** Real first-admin enrollment, MFA, TOTP, logout, CSRF, CORS and private runtime role were exercised on the restored database. See the exact-version rehearsal record above. |
| Owner VPS, Supabase and Cloudflare | **NOT RUN.** Hostname activation, managed TLS, ACLs, the actual Tunnel/Pages/Access setup and the authenticated browser decision gates require the owner. |
