# MOMAP staging release candidate

For the FORPSI and Supabase owner procedure, use [the RC1 owner checklist](STAGING-RC1-OWNER.md) and its exact-version rehearsal record.

This runbook is for the owner of `momap-vps-01`. Use a separate staging database or Supabase project. The currently identified Supabase instance has no MOMAP migration history. Its use still requires explicit approval, a verified backup and a disposable restore rehearsal. The staging Compose file does not start PostgreSQL.

## Host preparation and configuration

On the VPS, verify Docker 29.10.2 and Compose v5.8.1. Use the exact reviewed draft commit for `MOMAP_RC_SHA`. Run the following from the owner's authenticated repository session and create the release directory under `/opt/momap` with an operator account that can build containers.

```bash
export MOMAP_RC_SHA=<full-reviewed-commit>
sudo install -d -m 0750 -o "$(id -un)" /opt/momap /opt/momap/releases
sudo install -d -m 0700 -o "$(id -un)" /opt/momap/private
git clone --no-checkout https://github.com/orig9511/magyarorszag-felfedezo.git "/opt/momap/releases/$MOMAP_RC_SHA"
cd "/opt/momap/releases/$MOMAP_RC_SHA"
git checkout --detach "$MOMAP_RC_SHA"
test "$(git rev-parse HEAD)" = "$MOMAP_RC_SHA"
```

Create `/opt/momap/private/runtime.env` and `/opt/momap/private/migrate.env` with mode 0600. Both use the name `ConnectionStrings__Momap`, with different credentials. Migration credentials belong only in the migration file. Keep credentials outside the build context and avoid printing `docker compose config`, container environment or connection strings. Use `config --quiet`.

Use Npgsql `SSL Mode=VerifyFull` with the provider hostname and trusted certificate chain. If the provider requires a separately distributed CA, mount it read-only and set Npgsql's `Root Certificate` to its container path. Use a direct endpoint or a verified session-mode pooler. The migration and acquisition engines use session-level coordination, so transaction-mode pooling is unsuitable. Have the owner create a private `momap_staging` schema owned by the migration role. Keep it outside Supabase Data API exposed schemas and confirm that `anon`, `authenticated` and other browser-facing roles lack access and default grants on it. Use `Search Path=momap_staging,extensions` if PostGIS is installed in `extensions`, substituting the observed extension schema when different. Verify application tables and EF history land in `momap_staging` before opening ingress. Scope runtime grants to needed tables, sequences and migration-history reads. Do not grant the runtime role migration ownership.

Use a separate non-secret `/opt/momap/staging.env`:

```dotenv
MOMAP_RELEASE_TAG=<same-full-reviewed-commit>
MOMAP_RUNTIME_ENV_FILE=/opt/momap/private/runtime.env
MOMAP_MIGRATION_ENV_FILE=/opt/momap/private/migrate.env
MOMAP_API_PORT=5278
MOMAP_ALLOWED_ORIGINS=https://momap-frontend.pages.dev
MOMAP_ADMIN_ORIGINS=https://admin-staging.example.invalid
MOMAP_AUTH_COOKIE_SAMESITE=Lax
MOMAP_TRUST_FORWARDED_HEADERS=false
MOMAP_FORWARDED_PROXY=
```

Replace the example admin origin with the verified origin. Staging binds the API to loopback. Terminate public TLS at an owner-managed reverse proxy or Tunnel. Before opening HTTPS admin ingress, verify that the proxy overwrites client-supplied forwarding headers, sends `X-Forwarded-Proto: https` and that the API sees the expected proxy IP. Set `MOMAP_FORWARDED_PROXY` to that exact IP and enable `MOMAP_TRUST_FORWARDED_HEADERS=true`. The API trusts one hop and requires a recognized HTTPS scheme for Secure antiforgery. Do not expose port 5278 directly to the internet. Persist and back up the `momap-staging_dataprotection` volume separately, with restricted access and encrypted storage. Losing that volume invalidates existing cookies and antiforgery tokens.

## Preflight, migration approval and start

Record the output of the following read-only query on the authorized staging connection, with credentials supplied privately. Verify PostgreSQL 17, PostGIS 3.3.7, database identity and the extension schema. Run the exact version rehearsal against an isolated restored or disposable database before approving the real migration.

```sql
SELECT current_database(), current_setting('server_version');
SELECT extname, extversion, nspname
FROM pg_extension JOIN pg_namespace ON pg_namespace.oid = pg_extension.extnamespace
WHERE extname = 'postgis';
SELECT PostGIS_Lib_Version(), ST_X(ST_Transform(ST_SetSRID(ST_MakePoint(650000, 200000), 23700), 4326));
```

The migration order retains the six reconciled IDs from `20261221145601_InitialDatabase` through `20261221205729_Phase02AdministrativeImportHistory`. `20261222205920_RestoreIdentityAndAdminSessions` is seventh. It adds Identity/session tables and fields, backfills existing users, and narrows `users.status` and `users.normalized_email` to 32/256 characters. For a database that already contains users, check lengths and normalized-name uniqueness on the restored copy before applying. Preserve original user IDs and verify history rows. Agent A adds no migration. The reconciled geometry operations use standard PostGIS functions. A static compatibility review is not an exact 3.3.7 runtime rehearsal.

Build images first. Apply the migration only after a separately scoped owner approval and verified encrypted backup/restore. Keep the staging app unexposed during the change. The migration profile is explicit and the API remains unready with pending migrations.

```bash
cd "/opt/momap/releases/$MOMAP_RC_SHA"
stack=(docker compose --env-file /opt/momap/staging.env -p momap-staging -f compose.staging.yaml)
"${stack[@]}" config --quiet
"${stack[@]}" --profile migration build migrate api worker
# Run only after verifying the staging target, backup, restore rehearsal and owner approval.
"${stack[@]}" --profile migration run --rm --no-deps migrate
"${stack[@]}" up -d --wait --wait-timeout 120 api worker
curl --fail --silent --show-error http://127.0.0.1:5278/health/live
curl --fail --silent --show-error http://127.0.0.1:5278/health/ready
test "$(curl -s -o /dev/null -w '%{http_code}' http://127.0.0.1:5278/api/admin/session)" = 401
"${stack[@]}" logs --no-color worker | grep 'Data Engine is disabled'
```

Run the first administrator provisioning only after staging approval, from an owner-controlled interactive terminal using the already built worker image and private credentials. An operational bootstrap requires a role authorized to write Identity and audit tables, and an operator-verified email. The CLI prompts for the new password and confirmation.

```bash
"${stack[@]}" run --rm --no-deps worker provision-admin --email '<verified-staging-admin>' --confirm-email-verified
```

Complete authenticator enrollment and store recovery codes securely. Validate anonymous denial, pre-MFA denial, post-MFA authorized access, CSRF rejection and session revocation.

## Cloudflare Pages and browser checks

`scripts/build-staging-pages.sh frontend https://<public-api-origin>` and the corresponding `admin` command build static artifacts in `apps/<app>/dist/browser`. The only runtime value inserted is the public API origin. Supply no origin to use same-origin `/api`. Deploy output only after owner approval. Leave the default app assets without credentials.

Recommended admin topology uses a same-origin `/api` reverse proxy behind an Access-protected custom admin hostname. A same-site HTTPS API on another origin can also work with exact admin CORS and credentialed requests. The Pages aliases and a separate VPS hostname may be cross-site. That arrangement needs secure `SameSite=None` cookies, exact admin CORS, credentialed requests and the protected API path covered by Access policy. Browser third-party cookie blocking can still break it. SameSite does not bypass that restriction. Use a same-origin proxy if the browser blocks third-party cookies. The API permits credentials only on the exact admin allowlist and enforces `X-Momap-CSRF` for state-changing requests.

For each staging hostname and deploy alias, test in a clean browser profile with no Access cookie. Confirm anonymous access to the admin route and static asset aliases redirects to Access, or the alias is disabled. A successful response to an anonymous request for admin content requires an owner fix before exposing the deployment. Then sign in through Access and repeat password, MFA, antiforgery and logout with Network and Storage panels. Confirm cookies are Secure, HttpOnly, host-only and use the expected SameSite value. Confirm successful admin preflight from the approved admin origin and denial from the public origin. If Access redirects preflight, use a same-origin path or an owner-reviewed OPTIONS policy that returns CORS headers without admitting unauthenticated writes. Confirm admin session tokens are never available to client JavaScript and failed CSRF returns 400. Do not publish production credentials to test this.

## Fixture exercise and rollback

Use only a loopback disposable PostGIS database named `momap_test_*` for the synthetic exercise. Set `MOMAP_TEST_DB` and `ConnectionStrings__Momap` to that fixture database, then run:

```bash
dotnet test tests/Momap.IntegrationTests/Momap.IntegrationTests.csproj \
  --filter FullyQualifiedName~StagingFixtureTests
```

This checks blocked pending acquisition, a synthetic approved feed, staging, operator moderation, snapshot switch, public viewport and rollback. It uses no source-network or provider calls. `scripts/staging-compose-smoke.sh` builds and runs the actual staging API, migrator and disabled worker with a separate throwaway PostGIS override. It checks database and migration readiness, CORS and a CSRF token across API recreation.

For application rollback retain the previous exact source and image tag. Bring up the previous images using their reviewed environment and the same Compose project and Data Protection volume. Rehearse backward compatibility against the post-migration schema before using an older release. Never run down migrations automatically. If the schema and old application are incompatible, use a reviewed forward fix or owner-approved restore and switch to the restored database. Verify health, login and snapshot reads before restoring ingress. Never use `docker compose down -v` on staging.
