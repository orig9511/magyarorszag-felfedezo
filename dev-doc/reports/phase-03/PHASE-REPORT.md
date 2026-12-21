# Phase 03 — Core API and frontend integration

**Status: PARTIAL.** The public read API, PostGIS-backed filters, Angular integration, local fallback, and targeted tests are implemented. Official county boundaries, generated TypeScript client generation, full acceptance E2E coverage, and remote OpenFreeMap rendering are not verified; no GitHub Actions run has evaluated the current changes.

**Branch:** `integration/momap-2-phase-02-07`
**Baseline:** `f547c8e772641b3e0879da26503d9dfc025fd987`
**Checkpoint:** pending commit; this report is included in the Phase 03 checkpoint.
**Previous phase:** Phase 02 remains PARTIAL; its licensed official boundary-data blocker also limits the Phase 03 counties acceptance criteria.

## Delivered

- Added public, read-only `/api/v1` routes for counties and geometry, settlements, POI viewports/details, event lists/viewports/upcoming/details, and published guides. Existing Angular `/api` routes retain their legacy array responses while canonical endpoints expose bounded page envelopes.
- Added PostGIS-backed spatial intersection, category/date/area filters, validated viewport bounds, bounded cursor pagination, public-only visibility, provenance fields, and GeoJSON geometry responses.
- Added integration and contract coverage for API responses, filters, aliases, pagination, event details, SQL-injection inputs, OpenAPI schemas, and the POI GIST query plan.
- Aligned frontend DTO nullability and local API proxy configuration; added a controlled local map-style fallback for external style failures.
- Fixed the mobile cookie banner/list-toggle overlap and keyboard focus visibility; registered an SVG favicon.
- Updated the GitHub Actions .NET test step to set both `MOMAP_TEST_DB` (used by the integration-test fixture) and `ConnectionStrings__Momap` (used by API dependency injection) to the same isolated CI PostGIS database. Updated the README with the matching test configuration and local migration/start commands.

The fixture database contains explicitly synthetic areas and locations only. These are not authoritative administrative boundaries and must not be presented as real county geometry. The public API adds no write or management endpoints; no administrative authentication behavior is claimed.

## Verification

The current implementation was tested locally before the final documentation/workflow-only correction:

| Check | Result |
|---|---|
| .NET build | PASS, 0 warnings and 0 errors |
| .NET formatting | PASS |
| .NET tests | PASS, 9 unit + 14 integration + 8 contract = 31 passed |
| Angular production build | PASS; existing CommonJS optimization warnings for `maplibre-gl`, `qrcode`, and `polygon-clipping` remain |
| Frontend logic tests | PASS, 38/38 |
| `npm ci` | PASS |
| Browser smoke, desktop and 390×844 mobile | Local API proxy requests for counties, county geometry, POI viewport, and event viewport returned HTTP 200. Mobile list toggle remained clickable with no horizontal overflow or cookie-banner overlap. This was a fixture/local-service smoke, not complete acceptance E2E coverage. |
| OpenFreeMap | BLOCKED: style request failed with `ERR_NAME_NOT_RESOLVED`; remote style/tile rendering is unverified. The handled map-error/fallback state retained list access. |
| GitHub Actions on this final branch state | NOT RUN; no CI result is claimed. The workflow now supplies both connection settings to the test process. |
| npm audit | NOT rerun; Phase 03 did not change the frontend dependency graph. The existing CI dependency gate remains configured. |
| Docker Compose | Not rerun; Compose configuration was unchanged from the prior recorded check. |

Commands used for the local build/test checks are `DOTNET_ROOT=/tmp/dotnet10 /tmp/dotnet10/dotnet build Momap.sln --no-restore -warnaserror`, `DOTNET_ROOT=/tmp/dotnet10 /tmp/dotnet10/dotnet format Momap.sln --verify-no-changes --no-restore`, `dotnet test Momap.sln --no-build --no-restore` with both test and application connection settings pointed at the isolated loopback PostGIS database, and `npm run build` / `npm test` from `apps/frontend`. The local test database was `momap_test_phase03_20261222` on loopback port `55439`; credentials are intentionally omitted. VSTest artifacts were directed to `/tmp/vstest-artifacts-phase03`. No browser screenshot or trace was retained in the repository.

## Open blockers and remaining acceptance work

- **PHASE03-DATA — Official geography unavailable:** official, licensed geometries for the 20 administrative units have not been verified or imported. API geometry behavior is tested with synthetic fixtures only.
- **PHASE03-MAP — External provider unavailable:** OpenFreeMap DNS resolution failed in this environment. Verify style and tile reachability, attribution, and provider terms from the supported CI/browser environment before claiming remote map rendering.
- **PHASE03-CLIENT — Client generation incomplete:** frontend typings were aligned manually; the specification's generated TypeScript client is not yet produced.
- **PHASE03-E2E — Acceptance matrix incomplete:** the local desktop/mobile smoke does not cover the full county-selection, category/date, marker/detail, empty-state, and API-unavailable interaction matrix. No retained screenshot or trace evidence is available.
- **PHASE03-CI — Final-code CI pending:** the corrected workflow has not yet run on the current code. Confirm the test process receives both database settings in GitHub Actions.
- No dependencies were added. No live scraping, remote database write, production deployment, or public write API was introduced.

## Decisions and rollback

- Preserve the existing frontend routes and array response shape; use canonical versioned routes for the new page-envelope contracts.
- Keep the configured external map style and use the controlled local fallback on provider failure. Do not mark the remote map as verified.
- Continue with independent Phase 04 work while the documented external/provider and data-source blockers remain open; keep Phase 03 PARTIAL.
- To roll back this phase before integration, revert only the Phase 03 checkpoint commit on the integration branch. Phase 03 API operations are read-only; test data was confined to the isolated local PostGIS database. No migration or remote database change was made by this phase.
