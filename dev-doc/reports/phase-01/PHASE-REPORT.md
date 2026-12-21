# Phase 01 — Backend foundation

**Status: BLOCKED (frontend security gate; Compose and final GitHub workflow pending)**
**Branch:** `phase/01-backend-foundation`
**Baseline:** `main` at `bd8c9f9c4af1a1f704534ab2ce1054654aab06b6` (merge commit for PR #20)
**Implementation commits:** foundation `f1ead49c5eb9130225709fae59b828445f7fc1c4`; frontend security remediation `c17ce7e2d41bc5a6cf2c1ee34ceb9073184ef24e`
**Pull request:** #22, draft; final-code workflow run `50777204411` requires owner approval before any jobs
**Runtime:** .NET SDK 10.0.405, Node v26.13.1, npm 11.20.0, Linux; documentation refreshed 2026-12-21

## Delivered

- Added a locked .NET 10 solution with API, Domain, Application, Infrastructure and DataEngine projects, plus unit, integration and contract test projects.
- Added WGS84 point and bounds value objects, infrastructure registration for EF Core/Npgsql/NetTopologySuite, typed origin configuration validation, RFC 7807 handling, structured JSON logging, correlation IDs, health endpoints and Development-only Swagger.
- Added an inert Worker Service shell. It performs no outbound fetching and registers no scraper.
- Added a local-only PostGIS Compose definition, placeholder environment settings, and Phase 01 CI covering locked restore, build, format, tests, Angular production build and the existing discovery tests.
- Preserved the Angular product UI while upgrading Angular 17→21.2.28 (major versions in order), MapLibre 4→5.24.2, and the supported TypeScript version. The official Angular application-builder migration moved production and dev-server targets from the legacy Webpack builders to `@angular/build`.
- Adapted the map feature result type to MapLibre 5's `querySourceFeatures` signature. No NestJS source or declared dependency was changed; the legacy backend package name/version set in the lock graph remains unchanged.
- Added an audit helper that walks only the frontend workspace's lockfile dependency graph and fails on every unresolved high/critical finding. It deliberately does not suppress advisories from frontend build tooling.
- No production database, authentication, schema migration, scraping, or deployment was changed or introduced.

## Verification

All commands below ran from the repository root unless noted.

| Command | Result |
|---|---|
| `DOTNET_ROOT=/tmp/dotnet10 PATH=/tmp/dotnet10:$PATH dotnet build Momap.sln --no-restore -warnaserror` | PASS, exit 0, 0 warnings |
| `DOTNET_ROOT=/tmp/dotnet10 PATH=/tmp/dotnet10:$PATH dotnet format Momap.sln --verify-no-changes --no-restore` | PASS, exit 0 |
| `DOTNET_ROOT=/tmp/dotnet10 PATH=/tmp/dotnet10:$PATH dotnet test Momap.sln --no-build --no-restore` | PASS, 21 passed (9 unit, 4 integration, 8 contract), 0 failed/skipped |
| `DOTNET_ROOT=/tmp/dotnet10 PATH=/tmp/dotnet10:$PATH dotnet list Momap.sln package --vulnerable --include-transitive` | PASS, no vulnerable .NET packages reported |
| `npm ci` | PASS, clean install from the updated lockfile; 1,116 packages installed |
| `npm run build --workspace=apps/frontend` | PASS, production initial bundle 427.58 kB; CommonJS warnings remain for MapLibre, qrcode and polygon-clipping |
| `node --test apps/frontend/tests/discovery.test.cjs` | PASS, 38/38 |
| `node scripts/audit-frontend-dependencies.cjs /tmp/phase01-audit.json` | **BLOCKING**, exit 1; frontend lock graph contains 1 critical and 2 high affected packages (cross-spawn, glob, tar) |
| `npm audit` | 65 monorepo findings: 1 critical, 10 high, 51 moderate, 3 low; this aggregate includes the legacy backend and is not used as the frontend-only gate |
| Angular major migrations | Angular CLI update path used for 17→18→19→20; the 20→21 package update was attempted but npm workspace dependency discovery prevented the full update. The official `use-application-builder` migration completed successfully. No deprecated bootstrap or router APIs are used by the app. |
| Kestrel smoke at `http://127.0.0.1:5188` | PASS in the unchanged Phase 01 implementation: `/health/live` and `/health/ready` returned 200 |
| `GET /swagger/v1/swagger.json` | PASS in the unchanged Phase 01 implementation: OpenAPI 3.0.4 documents both health endpoints |
| Isolated PostGIS check | PASS in the prior Phase 01 session (`momap|t`); no migrations run; source/configuration unchanged |
| `docker compose version` | BLOCKED: Docker daemon is available, but the Compose CLI/plugin is not installed |
| Browser smoke | BLOCKED: the browser service could not reach the local dev server; the app's API proxy also had no legacy backend on `127.0.0.1:3000`. No fixture-backed browser result is claimed. |
| GitHub Actions / Compose runner | **BLOCKED** on final code: run `50777204411` for `c17ce7e2d41bc5a6cf2c1ee34ceb9073184ef24e` concluded `action_required` before starting any jobs; owner approval is required |
| Local secret scan | No dedicated local scanner is available; targeted credential-pattern scan found no matches; `.env.example` contains placeholders only |

The 4 passing .NET integration tests include the regression asserting `X-Correlation-ID` remains present on an HTTP 500 response.

The original MapLibre critical advisory was addressed by MapLibre 5.24.2. The remaining frontend lock-graph findings are development/build-time dependencies in Angular CLI tooling, not browser runtime packages; they still block because the authorized policy does not allow accepting high/critical risk. `cross-spawn@7.0.6` is shared with the legacy backend tree, so changing the shared copy would violate the no-Nest-dependency-change constraint without owner approval. The current CLI dependency ranges also provide no compatible patched `glob` or `tar` release.

## Gate and disposition

The .NET build/format/tests and Angular build/logical tests pass on the current code. The frontend security gate is **not green**: three high/critical lock-graph findings remain. Local Compose is unavailable, and final-code workflow run `50777204411` stopped at `action_required` before any jobs; approval was not bypassed. No risk was accepted. Therefore this phase is not eligible for merge or Phase 02 continuation; keep PR #22 in draft.

No PDF report was generated: `pandoc`, LibreOffice, Chromium and `wkhtmltopdf` are not installed. Markdown and JSON reports are authoritative for this update.

## Rollback

This phase adds files without changing the existing frontend or database schema. To discard the phase, close its unmerged PR and delete `phase/01-backend-foundation` only after preserving any desired report artifacts. No database rollback is needed because no migration was applied.
