# Architekturális specifikáció
## Topológia és függőségi irány
Web `apps/web` (Angular 17 jelenleg; célzott framework upgrade csak tesztelt ADR után) → `services/Momap.Api` HTTPS JSON/GeoJSON → Application → Domain; Infrastructure csak interface implementáció. Admin `apps/admin` külön origin → azonos API/admin route RBAC és MFA; DataEngine worker → Application queue + storage, adatbázis ugyanazon PostgreSQL instance logikailag külön szerepkörrel. Pub/sub és Redis csak mérés után, microservice nincs.
## Modulok
Discovery: geospatial POI lekérdezés és viewport cache; Geography: counties/settlements; Catalog: POI + provenance; Events: canonical event és event_occurrence; Guides: owner, QR/token; Identity: accounts, organizations, membership/RBAC; Ingestion: source policy, adapters, run, staging, review; Moderation: decisions/audit; Publication: versioned snapshot manifest, atomic current pointer; Analytics: aggregated technical metrics without PII; Monetization: ad slot/featured label only scaffolding, checkout out-of-scope.
## Fő szerződések
HTTP: /api/v1; kompatibilitási `/api` alias az átvett Angularhoz, előbb contract testekkel. JSON camelCase, DB snake_case, C# PascalCase. UTC ISO-8601 offset/Z. ID UUID; paginálás cursor / safe limit. DB geometry SRID 4326. MapLibre kezeli a renderinget, képernyő viewport request BBox és zoom; 4 szélességi/hosszúsági koordináta külön, nincs per-marker roundtrip. Cache invalidáció snapshot versionnel, nyitvatartás csak megbízható forrással.
## Környezetek
Local: PostGIS Docker, API + worker + Angular, fixture adat. Dev: Supabase `momap-dev` (ha hozzáférés), titkok env/secret; opcionálisan Cloudflare preview csak statikus web. Staging később külön DB és storage. Production Phase 09 után.
## Frontend megőrzés
Lehetőség szerint meglévő komponensek és stílus újrafelhasználása. Előbb frontend leltárból route parity matrix; `app.component` vs `app-with-events` duplikáció feloldása bizonyítékkal; Angular új verzióra upgrade külön ADR, ne a backend foundation alatt. Mobile cookie-banner BUG-012 javítása Phase03. Style fallback OSM/MapLibre policy és forrás attribution ellenőrzése. Admin ne éljen public web app alatt.
## Cloudflare
Pages statikus Angular build és admin külön Pages projekt, DNS/CDN/HTTPS. R2 média és snapshot S3-compatible adapterrel; bucket private default, public media signed/controlled, cache headers/retention. API/worker hosting: Docker VPS a preferált baseline, Cloudflare Containers csak költség- és operational fit vizsgálat után. Cloudflare Workers nem natív, tartós .NET process runtime.
