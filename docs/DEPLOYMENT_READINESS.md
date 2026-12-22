# MOMAP deployment readiness

## Hosting model

- Public Angular Pages application: `magyarorszag-felfedezo.pages.dev`
- Standalone admin Pages application: `momap-admin.pages.dev`
- Independently hosted ASP.NET Core API: no production host selected
- Independently hosted .NET DataEngine worker: no production host selected
- PostgreSQL/PostGIS: local disposable Compose or an owner-approved Supabase project
- Cloudflare Pages hosts only static Angular output; it does not host the .NET process.

## API routing

Default runtime behavior is same-origin `/api`. Configure the Angular runtime file in each Pages deployment:

```javascript
window.MOMAP_CONFIG = {
  apiBaseUrl: "https://api.example.invalid"
};
```

Do not place credentials or secrets in this file. If the API is same-origin through a reverse proxy, leave `apiBaseUrl` empty.

Allowed browser origins must be exact HTTPS origins in `MOMAP_ALLOWED_ORIGINS`. Cross-origin cookie authentication requires `MOMAP_AUTH_COOKIE_SAMESITE=None` and `MOMAP_HTTPS_REDIRECTION=true`. Same-origin or same-site proxy deployments may use `Lax` or `Strict`.

## API environment

Required:

- `ConnectionStrings__Momap`
- `MOMAP_ALLOWED_ORIGINS`
- `MOMAP_AUTH_COOKIE_SAMESITE`
- `MOMAP_DATA_PROTECTION_PATH`
- `MOMAP_TRUST_FORWARDED_HEADERS`
- `MOMAP_HTTPS_REDIRECTION`

The API uses `X-Momap-CSRF` for state-changing requests, secure HTTP-only Identity cookies and server-side session revocation. Cloudflare Access is an additional perimeter control and must not replace server authorization.

## Trusted proxies

Set `MOMAP_TRUST_FORWARDED_HEADERS=true` only behind a reviewed reverse proxy or Cloudflare tunnel. The API reads `X-Forwarded-For` and `X-Forwarded-Proto`, clears the default proxy trust lists and does not trust forwarded headers by default.

Enable HTTPS redirection and HSTS only after the external TLS path is confirmed. Terminate TLS at the provider reverse proxy or load balancer, then forward to the API over its private network or loopback.

## Supabase compatibility

Use an explicit `Host`, `Port`, `Database`, application runtime role and migration role in the EF connection string. Supabase IPv4/IPv6 pooling depends on project networking and must be selected with provider evidence.

Recommended separation:

- Migration credential: least privilege to run reviewed EF migrations, with no application runtime exposure.
- Runtime credential: CRUD privileges on application tables, no migration or PostGIS extension administration.
- Pooler port and direct port must be tested separately; no connection string is approved as production-ready until loopback-free evidence exists.
- Require TLS; verify the provider certificate policy and record the exact Supabase host and connection mode.
- Do not store service-role keys or migration credentials in Angular, Git, Pages variables, Dockerfiles or image layers.

## Migration rehearsal

Run EF migrations only against disposable PostgreSQL/PostGIS and a disposable restored copy of the previous schema:

```bash
docker compose up -d --wait postgis
docker compose run --rm migrate
dotnet tool run dotnet-ef migrations has-pending-model-changes \
  --project services/Momap.Infrastructure \
  --startup-project services/Momap.Api \
  --context MomapDbContext
```

The migration runner is fail-open only in the sense that it has no secret values; it is not authorized to run against a production database.

## Backup and restore

Before a production migration, owner approval requires:

- Encrypted database backup
- Migration and restore rehearsal
- Verified row counts and key IDs
- PostGIS extension/version record
- Retained SQL migration order
- Documented forward-fix rollback; no destructive down script
- Application Data Protection key backup
- Data Protection key rotation procedure

No actual Supabase backup or restore was performed in this environment.

## Container readiness

The provider-neutral Compose stack contains:

- PostgreSQL/PostGIS
- Migration runner
- API
- Disabled-by-default DataEngine worker
- Public Angular container
- Standalone admin container

Start locally:

```bash
docker compose up -d --wait
curl -f http://127.0.0.1:5278/health/live
curl -f http://127.0.0.1:5278/health/ready
```

The public UI listens on loopback port 8080 and admin on loopback port 8081. Nginx containers use HTTP internally; a host TLS proxy is required for deployed use.

## Open owner actions

- Select the API and worker host.
- Supply exact API origin and Cloudflare Pages origins.
- Configure Supabase runtime/migration credentials outside Git.
- Approve a one-time administrator provisioning action.
- Approve migration and backup/restore rehearsal.
- Verify Cloudflare Access plus server-side Identity together.
- Approve production deployment and live source activation.
