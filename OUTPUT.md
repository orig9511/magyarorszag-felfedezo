# MOMAP – MAPS-002

**Status: PARTIAL / SQL DESIGN ONLY.** 2026-11-08.

- Created `apps/backend/src/migrations/proposals/003_momap_guides.sql`: additive, transactional proposed organizations, memberships, guides and curated guide POI/event relations.
- Created `apps/backend/tests/guide-schema.test.cjs`: static SQL contract tests (NOT EXECUTED).
- Detailed migration safety and tenant isolation design: `docs/outputs/MOMAP-MAPS-002.md`.
- NO database schema/data changes, NO migration execution, NO deployment, NO map engine/tile changes.
- GitHub source commit verification only. Build and tests UNVERIFIED.
- Next: read-only DB schema check, test environment, authenticated tenant-aware API, then guest UI.

# MOMAP 2.0 — Agent B DI-00 through DI-04

**Status: PARTIAL.** DI-00 inventory passed on the verified remote integration baseline. DI-01 application validation is partial; DI-02–04 have a frontend-only fixture prototype. Authentication, API integration, server-side RBAC, and shared schema/contract work remain blocked pending the owner-approved contract/migration handoff and ADR-016 dependency/security gate.

- Isolated branch: `feature/di-platform-operations`, based on `61cf5b70ed4db96534fd774782f0b27097b7d55c`; remote integration HEAD matched at inventory time. Implementation checkpoint commit: `39ff4b3d878d78bb0d5540e624ed2f46a3b28ceb`.
- Verified platform: ASP.NET Core 10 API, standalone Angular `apps/frontend`, EF Core/PostGIS migrations, root PostGIS Compose service, and `.github/workflows/phase-01.yml`.
- Current API exposes public read routes only. Existing Access UI calls absent `/api/access/*` and `/api/partner/*` routes. Client-side role checks are not server-side RBAC; no auth implementation was added.
- Added `apps/frontend/src/app/features/access/data-operations.component.ts` and `/admin/demo`: visibly fixture-only, read-only source/run, EUR 0 AI, moderation evidence, and snapshot examples. All mutation/provider/import/export controls are disabled.
- Frontend verification: `cd apps/frontend && npm ci` PASS (328 packages); `npm test` PASS (38/38); `cd apps/frontend && npm audit --audit-level=high` PASS (0 findings); `cd apps/frontend && npm run build` PASS (existing CommonJS optimization warnings).
- Browser smoke: local `/admin/demo` returned HTTP 200; Playwright verified the source/AI/moderation views, zero AI budget, disabled writes, and no API or non-local HTTP requests.
- .NET build/tests BLOCKED: repository requires SDK 10.0.405, environment has only 11.0.101. No migrations, Docker services, production resources, external providers, or paid APIs were touched.
- Shared API contract and migration writer are awaiting owner confirmation; coordination request recorded on Agent A PR #23. Exact evidence, commands, blockers, and rollback are in `docs/di/agent-b/checkpoint.md`.
- Published draft PR #24 from `feature/di-platform-operations`; no CI checks were reported because the existing pull-request workflow trigger targets `main`, not the integration base. No workflow behavior was changed.

## MOMAP 2.0 — Phase 01 foundation

**Status: BLOCKED for Phase 01 integration; no merge to `main`.** A later owner instruction authorized isolated Phase 02–07 work on the integration branch without bypassing the existing Actions gate. The NestJS backend was removed from the active npm graph after its 96-file source tree was verified in history at `bd8c9f9c4af1a1f704534ab2ce1054654aab06b6`. `apps/frontend` now owns a standalone lockfile and uses Angular 22.3.4 / CLI 22.3.2.

The final standalone frontend verification passed: clean `npm ci` (328 packages), Angular production build, 38/38 actual logic tests, and `npm audit --json` with zero findings. Desktop and mobile Playwright fixture smoke also passed for county SVG rendering, county navigation, fixture API responses, and responsive overflow. This fixture is not backend integration. OpenFreeMap availability/rendering is explicitly deferred to the Phase 03 map integration gate; Phase 01 does not claim remote map rendering succeeded.

The previously passing .NET build/format, 21 tests, advisory scan, and runner PostGIS smoke are reused because their source/configuration is unchanged. Actions run `50796460669` on current PR head `a163b03` stopped with `action_required` before jobs; owner approval is required and was not bypassed. PR #22 remains draft; do not merge it or claim Phase 01 is integrated. See `dev-doc/reports/phase-01/`.

## 2026-12-21 — Phase 02 Lechner GeoPackage follow-up

The owner authorized only `https://inspire.lechnerkozpont.hu/inspire/atom/data/AdministrativeUnits2025.gpkg.zip`, supplied expected SHA-256 `ebac9e448f61a127ee99d8b6537c470756f15694cf938f39778f88ce5324348a`, and specified CC BY 4.0. Two direct download attempts failed with curl exit 6 because `inspire.lechnerkozpont.hu` did not resolve; a DNS-over-HTTPS request pinned to Cloudflare `1.1.1.1` timed out. No file was created, hashed, parsed, or imported. Owner-provided preliminary geometry checks are not .NET importer test evidence. Phase 02 remains PARTIAL; Phase 03–07 are not advanced on the basis of this failed gate. Details and exact commands are in `dev-doc/reports/phase-02/`.
