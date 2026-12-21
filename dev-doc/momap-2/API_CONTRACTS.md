# HTTP API v1 — frontend compatibility + target contracts
**Canonical base:** `/api/v1`. Legacy frontend `/api` routes explicit adapter-rel, nem duplikált endpoint logic. OpenAPI generated and TypeScript client built from it. Data contracts below *proposed*, must be confirmed by contract tests against frontend models in `dev-doc/reports/FRONTEND-INVENTORY.md`.
## Public read endpoints
| Verb + path | Params / válasz |
|---|---|
| GET /api/counties | CountySummary[] id,name,nameEn?,code,active,displayGeometry (GeoJSON), optionally `geometry` via detail |
| GET /api/counties/{id} | county summary; 404 structured ProblemDetails |
| GET /api/counties/{id}/geometry | GeoJSON Feature MultiPolygon, source attribution |
| GET /api/settlements?countyId=&q= | cursor-paginated settlement results |
| GET /api/pois/viewport | minLat,minLng,maxLat,maxLng,zoom?,countyId?,category?,limit? → {items, viewport, snapshotVersion, nextCursor?} |
| GET /api/pois/{id} | full POI with provenance/attribution, moderation-approved only |
| GET /api/events | from?,to?,countyId?,category?,q?,cursor?,limit? → event occurrence list |
| GET /api/events/viewport | BBox and same filters, occurrence date window required/defined default |
| GET /api/events/upcoming/{countyId} | upcoming occurrences |
| GET /api/events/{id} | canonical event, occurrences, provenance |
| GET /api/guides/public/{slug} | public guide metadata |
| GET /api/guides/public/{slug}/places | ordered guide places |
| GET /health/live, /health/ready | liveness separated from DB dependent readiness |
## Admin + partner
`/api/v1/admin/sources` CRUD/pause/verify, `/admin/runs` list/detail/retry with idempotency key, `/admin/review` queue/decide, `/admin/metrics` aggregate; `/api/v1/auth/*` login/logout/refresh/MFA; `/api/v1/organizations/*`; `/api/v1/partner/guides`; `/api/v1/partner/catalog`. Public POST/PATCH events prohibited except authenticated authorized moderation/partner workflow. Admin routes require role AND organization scope, not token-only check.
## Schema semantics
- Coordinates `-90 <= lat <= 90`, `-180 <= lng <= 180`; `minLat < maxLat`, `minLng < maxLng`; overly wide bbox/maxCount bounded; anti-meridian split only deliberate support. Default 200, maximum 1000 items; order deterministic (rank, id) for cursor safety.
- Time ISO 8601 UTC, `from <= to`, max window e.g. 90 days pilot; timezone displayed separately. `null` semantics explicit.
- Errors RFC7807 with `type,title,status,detail,traceId`; 401/403/404/409/422/429 differentiated; `Retry-After` on 429.
- ETag/snapshotVersion caching, no personalized response publicly cached; sponsored and source attribution explicit.
## Compatibility pitfalls from audit
Legacy `minLon/maxLon` vs frontend `minLng/maxLng`: choose canonical *Lng*, accept old alias temporarily with tests; do not silently ignore either. Legacy `events` model has startTime/endTime/venue/location/status etc, map occurrence DTO with stable names; inspect actual TS types before rewriting. `/api/access/*`, `/api/partner/*`, `guides` may need temporary adapters; backlog if Phase03 MVP excludes functionality, never claim feature parity prematurely.
## Contract testing
Generate OpenAPI snapshot; TS type generation, compile frontend; endpoint fixtures for every old route; no backend availability necessary for frontend-only smoke, but Phase03 PASS requires REAL API+PostGIS integration for counties/POIs/events/filtering and unauthorized denial.
