# MOMAP – MAPS-002

**Status: PARTIAL / SQL DESIGN ONLY.** 2026-11-08.

- Created `apps/backend/src/migrations/proposals/003_momap_guides.sql`: additive, transactional proposed organizations, memberships, guides and curated guide POI/event relations.
- Created `apps/backend/tests/guide-schema.test.cjs`: static SQL contract tests (NOT EXECUTED).
- Detailed migration safety and tenant isolation design: `docs/outputs/MOMAP-MAPS-002.md`.
- NO database schema/data changes, NO migration execution, NO deployment, NO map engine/tile changes.
- GitHub source commit verification only. Build and tests UNVERIFIED.
- Next: read-only DB schema check, test environment, authenticated tenant-aware API, then guest UI.

## MOMAP 2.0 — Phase 01 foundation

**Status: BLOCKED; do not merge or continue to Phase 02.** The .NET 10 foundation remains on `phase/01-backend-foundation`, based on integrated main `bd8c9f9`. The current re-run passes .NET build/format, all 21 tests and the .NET package advisory scan. Angular 21.2.28, MapLibre 5.24.2 and the official application-builder migration build successfully; 38 frontend logic tests pass.

The frontend lock-graph security gate remains blocked by critical `cross-spawn@7.0.6` and high `glob@13.0.7`/`tar@7.5.24` findings. No high/critical risk was accepted. Docker Compose is unavailable locally; the prior isolated PostGIS check passed but the Compose runner has not executed on the final code. Browser access to the local frontend server was unavailable, so no browser/fixture smoke is claimed. Details and exact advisories are in `dev-doc/reports/phase-01/`.
