# MOMAP – MAPS-002

**Status: PARTIAL / SQL DESIGN ONLY.** 2026-11-08.

- Created `apps/backend/src/migrations/proposals/003_momap_guides.sql`: additive, transactional proposed organizations, memberships, guides and curated guide POI/event relations.
- Created `apps/backend/tests/guide-schema.test.cjs`: static SQL contract tests (NOT EXECUTED).
- Detailed migration safety and tenant isolation design: `docs/outputs/MOMAP-MAPS-002.md`.
- NO database schema/data changes, NO migration execution, NO deployment, NO map engine/tile changes.
- GitHub source commit verification only. Build and tests UNVERIFIED.
- Next: read-only DB schema check, test environment, authenticated tenant-aware API, then guest UI.

## MOMAP 2.0 — Phase 01 foundation

**Status: BLOCKED; do not merge or continue to Phase 02 yet.** The .NET 10 foundation is committed as `f1ead49` on `phase/01-backend-foundation`, based on integrated main `bd8c9f9`. The .NET build/format/package scan and all 20 .NET tests pass; Angular production build and existing frontend logic tests pass 38/38.

The frontend dependency audit remains a blocking security review item (87 findings: 6 critical, 28 high). No frontend dependencies were changed. Docker Compose runtime validation is unavailable, although an isolated PostGIS check passed. Details and exact recorded results are in `dev-doc/reports/phase-01/`.
