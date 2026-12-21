# MOMAP – MAPS-002

**Status: PARTIAL / SQL DESIGN ONLY.** 2026-11-08.

- Created `apps/backend/src/migrations/proposals/003_momap_guides.sql`: additive, transactional proposed organizations, memberships, guides and curated guide POI/event relations.
- Created `apps/backend/tests/guide-schema.test.cjs`: static SQL contract tests (NOT EXECUTED).
- Detailed migration safety and tenant isolation design: `docs/outputs/MOMAP-MAPS-002.md`.
- NO database schema/data changes, NO migration execution, NO deployment, NO map engine/tile changes.
- GitHub source commit verification only. Build and tests UNVERIFIED.
- Next: read-only DB schema check, test environment, authenticated tenant-aware API, then guest UI.

## MOMAP 2.0 — Phase 01 foundation

**Status: BLOCKED; do not merge or continue to Phase 02.** The NestJS backend was removed from the active npm graph after its 96-file source tree was verified in history at `bd8c9f9c4af1a1f704534ab2ce1054654aab06b6`. `apps/frontend` now owns a standalone lockfile and uses Angular 22.3.4 / CLI 22.3.2.

The final standalone frontend verification passed: clean `npm ci` (328 packages), Angular production build, 38/38 actual logic tests, and `npm audit --json` with zero findings. Desktop and mobile Playwright fixture smoke also passed for county SVG rendering, county navigation, fixture API responses, and responsive overflow. This fixture is not backend integration. OpenFreeMap availability/rendering is explicitly deferred to the Phase 03 map integration gate; Phase 01 does not claim remote map rendering succeeded.

The previously passing .NET build/format, 21 tests, advisory scan, and runner PostGIS smoke are reused because their source/configuration is unchanged. Actions run `50796460669` on current PR head `a163b03` stopped with `action_required` before jobs; owner approval is required and was not bypassed. PR #22 remains draft; do not merge or start Phase 02 until that approval and all required checks pass. See `dev-doc/reports/phase-01/`.
