# Phase 01 — Backend foundation

**Status: BLOCKED (security gate and required human workflow approval)**
**Branch:** `phase/01-backend-foundation`
**Baseline:** `main` at `bd8c9f9c4af1a1f704534ab2ce1054654aab06b6` (merge commit for PR #20)
**Implementation commit:** `f1ead49c5eb9130225709fae59b828445f7fc1c4`
**Pull request:** #22, draft; branch head at last check `7c7d30a83abbf5810f6303ff4dc4ea0ab809570f`
**Runtime:** .NET SDK 10.0.405, Node v26.13.1, npm 11.20.0, Linux

## Delivered

- Added a locked .NET 10 solution with API, Domain, Application, Infrastructure and DataEngine projects, plus unit, integration and contract test projects.
- Added WGS84 point and bounds value objects, infrastructure registration for EF Core/Npgsql/NetTopologySuite, typed origin configuration validation, RFC 7807 handling, structured JSON logging, correlation IDs, health endpoints and Development-only Swagger.
- Added an inert Worker Service shell. It performs no outbound fetching and registers no scraper.
- Added a local-only PostGIS Compose definition, placeholder environment settings, and Phase 01 CI covering locked restore, build, format, tests, Angular production build and the existing discovery tests.
- Preserved Angular source and dependencies. No NestJS implementation, production database, authentication, schema migration, scraping, or deployment was changed or introduced.

## Verification

All commands below ran from the repository root unless noted.

| Command | Result |
|---|---|
| `dotnet restore Momap.sln --locked-mode` | PASS, exit 0 |
| `dotnet build Momap.sln --no-restore -warnaserror` | PASS, exit 0, 0 warnings |
| `dotnet test Momap.sln --no-build --no-restore` | PASS, 20 passed, 0 failed, 0 skipped |
| `dotnet format Momap.sln --verify-no-changes --no-restore` | PASS, exit 0 |
| `dotnet list Momap.sln package --vulnerable --include-transitive` | PASS, no vulnerable .NET packages reported |
| `npm ci` | PASS, exit 0 (recorded in the Phase 01 session) |
| `npm run build -w apps/frontend` | PASS, exit 0; existing unused-file and CommonJS warnings remain |
| `node --test apps/frontend/tests/discovery.test.cjs` | PASS, 38/38 |
| `npm audit --workspace=apps/frontend` | **BLOCKING**, exit 1; 87 findings (6 critical, 28 high, 49 moderate, 4 low) |
| Kestrel smoke at `http://127.0.0.1:5188` | PASS: `/health/live` 200, `/health/ready` 200 |
| `GET /swagger/v1/swagger.json` | PASS: OpenAPI 3.0.4; `/health/live` and `/health/ready` documented |
| Isolated PostGIS check | PASS, database/PostGIS available (`momap|t`); no migrations run |
| `docker compose version` | BLOCKED: Compose CLI/plugin is unavailable; Compose runtime was not exercised |
| Local secret scan | No dedicated scanner was installed or exposed. A targeted credential-pattern scan returned no matches; `.env.example` contains placeholders only |
| GitHub Actions on `fc7e0fab8dbe084779e417a845ce2959db94c84c` | PASS: `Phase 01 foundation` run `50764270768`; build, format, tests, npm install, frontend build and frontend logic tests all succeeded |
| GitHub Actions on `7c7d30a83abbf5810f6303ff4dc4ea0ab809570f` | BLOCKED: run `50764415030` concluded `action_required` with no jobs; human approval is required |
| Copilot Code Review run `50764294471` | IN PROGRESS at last check |

The Angular production build reports pre-existing TypeScript unused-file and CommonJS optimization warnings. `npm audit` includes the directly used `maplibre-gl@4.7.1` advisory and Angular 17 dependency advisories. Dependencies were not upgraded because this phase preserves the frontend and the audit requires review of major-version remediation.

## Gate and disposition

The .NET, frontend build and frontend logic-test gates passed locally and in GitHub Actions on the preceding code-identical commit. The security gate is **not green** because the unchanged frontend dependency tree reports critical/high advisories. Compose runtime validation is unavailable. The latest PR workflow requires human approval; no retry or approval bypass was attempted. Therefore this phase is not eligible for merge or Phase 02 continuation. Keep this PR in draft until an authorized reviewer resolves the blockers and required checks.

No PDF report was generated: `pandoc`, LibreOffice, Chromium and `wkhtmltopdf` are not installed. Markdown and JSON reports are committed instead.

## Rollback

This phase adds files without changing the existing frontend or database schema. To discard the phase, close its unmerged PR and delete `phase/01-backend-foundation` only after preserving any desired report artifacts. No database rollback is needed because no migration was applied.
