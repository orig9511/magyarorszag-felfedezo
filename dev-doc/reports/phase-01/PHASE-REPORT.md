# Phase 01 — Backend foundation

**Status: BLOCKED (frontend security gate and runner-based Playwright smoke pending)**
**Branch:** `phase/01-backend-foundation`
**Baseline:** `main` at `bd8c9f9c4af1a1f704534ab2ce1054654aab06b6` (merge commit for PR #20)
**Implementation commits:** foundation `f1ead49c5eb9130225709fae59b828445f7fc1c4`; frontend security remediation `c17ce7e2d41bc5a6cf2c1ee34ceb9073184ef24e`
**Pull request:** #22, draft; corrected-workflow run `50781537149` concluded `action_required` before any jobs (owner approval required)
**Runtime:** .NET SDK 10.0.405, Node v26.13.1, npm 11.20.0, Linux; documentation refreshed 2026-12-21

## Delivered

- Added a locked .NET 10 solution with API, Domain, Application, Infrastructure and DataEngine projects, plus unit, integration and contract test projects.
- Added WGS84 point and bounds value objects, infrastructure registration for EF Core/Npgsql/NetTopologySuite, typed origin configuration validation, RFC 7807 handling, structured JSON logging, correlation IDs, health endpoints and Development-only Swagger.
- Added an inert Worker Service shell. It performs no outbound fetching and registers no scraper.
- Added a local-only PostGIS Compose definition, placeholder environment settings, and Phase 01 CI covering locked restore, build, format, tests, Angular production build and the existing discovery tests.
- Preserved the Angular product UI while upgrading Angular 17→21.2.28 (major versions in order), MapLibre 4→5.24.2, and the supported TypeScript version. The official Angular application-builder migration moved production and dev-server targets from the legacy Webpack builders to `@angular/build`.
- Adapted the map feature result type to MapLibre 5's `querySourceFeatures` signature. No NestJS source or declared dependency was changed; the legacy backend package name/version set in the lock graph remains unchanged.
- Uses npm's native workspace-scoped audit gate (`npm audit --workspace=apps/frontend --audit-level=high`) so advisory ranges and peer dependencies are evaluated by npm.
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
| `npm audit --workspace=apps/frontend --audit-level=high --json > /tmp/momap-final-gate-audit.json` | **BLOCKING**, exit 1; 1 critical (`cross-spawn`) and 3 high (`body-parser`, `picomatch`, `tar`). `glob@13.0.7` is moderate; the old helper misattributed monorepo severity and omitted peer dependencies. |
| `npm audit` | 65 monorepo findings: 1 critical, 10 high, 51 moderate, 3 low; this aggregate includes the legacy backend and is not used as the frontend-only gate |
| Angular major migrations | Angular CLI update path used for 17→18→19→20; the 20→21 package update was attempted but npm workspace dependency discovery prevented the full update. The official `use-application-builder` migration completed successfully. No deprecated bootstrap or router APIs are used by the app. |
| Kestrel smoke at `http://127.0.0.1:5188` | PASS in the unchanged Phase 01 implementation: `/health/live` and `/health/ready` returned 200 |
| `GET /swagger/v1/swagger.json` | PASS in the unchanged Phase 01 implementation: OpenAPI 3.0.4 documents both health endpoints |
| Isolated PostGIS check | PASS in the prior Phase 01 session (`momap|t`); no migrations run; source/configuration unchanged |
| Local `docker compose version` | BLOCKED locally: Docker Compose CLI/plugin is absent |
| GitHub Actions Compose smoke | PASS on runner, run `50777590946` / job `postgis-compose-smoke`, head `fa2a74744c8c5fa00746598d1c8fea8c8c69f05e`: Compose v5.1.3 started PostGIS with `--wait`; `pg_isready`, extension/version query and healthy status passed; `docker compose down --volumes --remove-orphans` completed and container absence was asserted |
| Browser smoke | BLOCKED / NOT RUN on Actions. The prior local browser service could not reach `127.0.0.1:4200`, and the proxy had no legacy API on `127.0.0.1:3000`. Landing/explore, map interaction, filters, mobile layout and console remain UNVERIFIED. |
| GitHub Actions current code | Run `50777590946` on `fa2a747` completed: Compose PASS; `build-and-test` failed at the then-current custom audit gate, so Angular build/logic-test steps were skipped. Corrected-workflow run `50781537149` on `5467773` ended `action_required` before jobs; Actions reports zero jobs, so the owner must approve it before the native workspace gate can run. |
| Local secret scan | No dedicated local scanner is available; targeted credential-pattern scan found no matches; `.env.example` contains placeholders only |

The 4 passing .NET integration tests include the regression asserting `X-Correlation-ID` remains present on an HTTP 500 response.

The original MapLibre critical advisory was addressed by MapLibre 5.24.2. The current frontend-only audit finds `cross-spawn@7.0.6`, `body-parser@1.20.4`, `picomatch@4.0.1` and `tar@7.5.24` in build/development paths. `cross-spawn`, `body-parser` and `picomatch` resolve to lock nodes shared by the legacy NestJS tree; scoped override experiments changed those shared nodes and were reverted to honor the no-legacy-dependency-change constraint. `tar@7` has no patched release; tar 8 is API-breaking and the locked `pacote@21.5.1` range requires tar 7. Exact IDs, ranges, attack preconditions and official sources are in `KNOWN-BUGS.md`. The previous custom gate also misattributed monorepo `glob` severity and omitted peer edges; the workflow now invokes npm's native workspace audit.

## Gate and disposition

Previously verified .NET build/format/tests and Angular build/logical tests pass; the latest completed runner run skipped frontend build/tests after its audit failure. Compose runner smoke passed on `fa2a747`. The corrected frontend workspace security gate remains **not green** (1 critical, 3 high), the corrected workflow is awaiting owner approval, and the requested runner-based browser smoke has not run. No risk was accepted. Therefore this phase is not eligible for merge or Phase 02 continuation; keep PR #22 in draft.

No PDF report was generated: `pandoc`, LibreOffice, Chromium and `wkhtmltopdf` are not installed. Markdown and JSON reports are authoritative for this update.

## Rollback

This phase adds files without changing the existing frontend or database schema. To discard the phase, close its unmerged PR and delete `phase/01-backend-foundation` only after preserving any desired report artifacts. No database rollback is needed because no migration was applied.
