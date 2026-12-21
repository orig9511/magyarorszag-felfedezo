# Supabase + Cloudflare setup guide (NO SECRETS IN GIT)
## Supabase user-owned steps
1. Account already registered. Create development project `momap-dev` in EU region if available; FREE only; choose generated strong password stored privately.
2. Dashboard → Database → Extensions → PostGIS; prefer `extensions` schema following Supabase docs. Verify extension installed `SELECT extname, extnamespace::regnamespace FROM pg_extension WHERE extname='postgis';` in SQL editor (read only).
3. Dashboard → Connect: determine direct or **session pooler** (IPv4 VPS often needs pooler); never copy connection URI into chat or public repository. Runtime service user least-privilege; migration role separate.
4. Before Phase02 actual remote migration, obtain secure dev secret via approved secret manager/CI variables. If agent has no authorized access, tests against local PostGIS are mandatory fallback and remote hookup is BLOCKED, not faked.
5. Disable public direct data access to private tables (appropriate schemas/roles/RLS if exposed); browser only calls ASP.NET API. Free-tier inactivity, limits and pricing need dashboard verification before commitment.
## Cloudflare user-owned steps
1. Account registered; domain purchase not needed yet. Pages project `momap-web-preview` and `momap-admin-preview` only after CI passes Phase07; previews can be configured later.
2. DNS/domain changes deferred until Phase09. Do not bind production names while API isn't ready.
3. R2 storage optional; creating billing/payment methods or turning on paid access requires explicit separate approval. Local S3/file adapter first.
4. Record non-secret config only: CLOUDFLARE_ACCOUNT_ID is account identifier, still avoid unnecessary logs; project names, region, planned DNS records. Keep tokens secret.
## Dev env example variables (names only)
`ASPNETCORE_ENVIRONMENT=Development`, `ConnectionStrings__Momap=...`, `MOMAP_STORAGE_PROVIDER=local`, `MOMAP_STORAGE_BUCKET=...`, `MOMAP_AUTH_ISSUER=...`, `Momap__DataEngine__Enabled=false`, `Momap__DataEngine__SnapshotDirectory=./data/snapshots`, `MOMAP_SCRAPING_NETWORK_ENABLED=false`, `MOMAP_ALLOWED_ORIGINS=http://localhost:4200`, `MOMAP_SOURCE_DEFAULT_ENABLED=false`.
## Provider comparison
Cloudflare Pages static hosting is sensible for both Angular apps. For always-on .NET API and scheduled worker prefer Docker VPS until measured RPS/CPU/cost favors Containers. Supabase = managed Postgres+PostGIS; Cloudflare D1 != PostGIS. Object storage R2 and database backups have distinct purposes.
## Primary references (verify as of use)
- https://supabase.com/docs/guides/database/connecting-to-postgres
- https://supabase.com/docs/guides/database/extensions/postgis
- https://developers.cloudflare.com/pages/platform/limits/
- https://developers.cloudflare.com/r2/pricing/
- https://developers.cloudflare.com/containers/platform/pricing/
