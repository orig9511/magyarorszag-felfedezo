# MOMAP – MAPS-002

**Status: PARTIAL / SQL DESIGN ONLY.** 2026-11-08.

- Created `apps/backend/src/migrations/proposals/003_momap_guides.sql`: additive, transactional proposed organizations, memberships, guides and curated guide POI/event relations.
- Created `apps/backend/tests/guide-schema.test.cjs`: static SQL contract tests (NOT EXECUTED).
- Detailed migration safety and tenant isolation design: `docs/outputs/MOMAP-MAPS-002.md`.
- NO database schema/data changes, NO migration execution, NO deployment, NO map engine/tile changes.
- GitHub source commit verification only. Build and tests UNVERIFIED.
- Next: read-only DB schema check, test environment, authenticated tenant-aware API, then guest UI.

## MOMAP 2.0 — Phase 01 foundation

**Status: BLOCKED; do not merge or continue to Phase 02.** Previously verified .NET build/format, 21 tests, .NET advisory scan, Angular production build and 38 frontend logic tests pass. Current source-only dependency versions remain unchanged.

The corrected frontend-only gate, `npm audit --workspace=apps/frontend --audit-level=high`, reports one critical (`cross-spawn@7.0.6`) and three high (`body-parser@1.20.4`, `picomatch@4.0.1`, `tar@7.5.24`). The previous custom gate falsely labeled `glob@13.0.7` high and missed peer dependencies; native npm workspace audit classifies that version's matching advisories as moderate. No high/critical risk was accepted. Shared patch versions were not changed because they would modify the legacy NestJS lock tree; tar 8 is an API-breaking major update and no compatible tar 7 fix exists.

GitHub Actions Compose/PostGIS smoke passed on runner on head `fa2a74744c8c5fa00746598d1c8fea8c8c69f05e` (run `50777590946`): startup, DB readiness, PostGIS extension/version, healthcheck and cleanup all passed. The same run's build-and-test job failed at the prior audit gate, so frontend build/tests were skipped. Corrected-workflow run `50781537149` on `5467773` stopped with `action_required` before jobs (zero jobs); owner approval is required to evaluate the new gate. Runner-based Playwright smoke has not run; browser behavior remains UNVERIFIED. PR #22 remains draft; Phase 01 and Phase 02 remain blocked. See `dev-doc/reports/phase-01/` for exact advisory IDs, ranges, paths, sources and required owner decision.
