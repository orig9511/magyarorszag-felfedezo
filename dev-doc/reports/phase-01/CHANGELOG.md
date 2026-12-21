# Phase 01 changelog

- Added the .NET 10 solution and modular API, Domain, Application, Infrastructure and DataEngine project skeletons.
- Added geography invariants, health and Development OpenAPI endpoints, typed origin validation, RFC 7807 responses, structured logs and correlation IDs.
- Added unit, API integration and OpenAPI/configuration contract tests.
- Added locked dependencies, local PostGIS Compose configuration, environment placeholders and Phase 01 CI.
- Preserved Angular source and package versions; recorded inherited dependency advisories without upgrading or suppressing them.
- No production deployment, external scraping, schema migration, or database write was performed.

## 2026-12-21 — Security blocker follow-up

- Upgraded Angular sequentially through 21.2.28 and MapLibre to 5.24.2; migrated the frontend to Angular's official application builder and updated the MapLibre 5 query result type.
- Added a lockfile-graph-aware frontend audit gate. It fails on three remaining build-time findings: critical `cross-spawn@7.0.6`, high `glob@13.0.7`, and high `tar@7.5.24`; no findings were accepted or suppressed.
- Verified that the backend package name/version set remains unchanged. The shared `cross-spawn` version was not globally updated because that would alter the legacy NestJS tree.
- Current .NET 10 build/format and all 21 unit, integration, and contract tests pass. Angular production build and 38 logical tests pass.
- Docker Compose plugin and browser access to the local development server remain unavailable. Final-code workflow run `50777204411` stopped at `action_required` before any jobs; owner approval is required.
- Security remediation commit `c17ce7e2d41bc5a6cf2c1ee34ceb9073184ef24e` was pushed to the existing PR #22 branch; the PR remains draft and blocked.
- Updated Phase 01 status and known issues; Phase 02 remains NOT_STARTED.

## 2026-12-21 — Final gate review

- Replaced the custom frontend graph script with `npm audit --workspace=apps/frontend --audit-level=high`; the custom logic missed peer dependencies and incorrectly projected monorepo `glob` severity onto frontend `glob@13.0.7`.
- The authoritative workspace audit now reports `cross-spawn@7.0.6` (critical), `body-parser@1.20.4` (high), `picomatch@4.0.1` (high) and `tar@7.5.24` (high). `glob@13.0.7` matches two moderate advisories only.
- Did not retain attempted npm overrides: cross-spawn/body-parser/picomatch lock nodes are shared with NestJS; changing them would violate the explicit legacy-dependency boundary. `tar@7` has no patched release and tar 8 has a breaking API.
- GitHub Actions Compose smoke passed on `fa2a747` (run `50777590946`); build-and-test stopped at the previous security gate. Runner-based Playwright smoke remains NOT RUN.
- Corrected-workflow run `50781537149` on `5467773` ended `action_required` before any jobs (zero jobs); owner approval remains required to evaluate the new workspace audit gate.
- Phase 01 remains BLOCKED; no risk accepted, no merge and no Phase 02 branch started.

## 2026-12-21 — Legacy dependency separation and frontend verification

- Verified the complete 96-file NestJS source tree exists in history at `bd8c9f9c4af1a1f704534ab2ce1054654aab06b6`; removed it and its active workspace/lockfile/legacy Compose wiring without deleting history.
- Made `apps/frontend` a standalone npm project with its own lockfile. Angular 22.3.4 / CLI 22.3.2 and `@lucide/angular` replace the incompatible Angular 21 icon integration; MapLibre remains 5.24.2.
- Clean `npm ci` added 328 packages; Angular production build passed; `npm test` passed 38/38; standalone `npm audit --json` reported zero vulnerabilities.
- Updated the TypeScript GeoJSON type imports and TypeScript 6 CommonJS test stubs; no test was disabled.
- Playwright desktop (1440×900) and mobile (390×844) fixture route smoke passed, including county SVG rendering, route navigation, geometry fixture HTTP 200, and no horizontal overflow. Remote OpenFreeMap verification is deferred to Phase 03; this is not backend integration.
- Reused the earlier .NET 21/21 and runner PostGIS results because the corresponding source/configuration was unchanged. Final CI later passed in run `50800556172`.
- Committed as `0d9f33d56fa801ce29c0c493a925b580c5ac5b95` and pushed to the existing phase branch; report commit is `0e0d32aa63ccaef79465a17e3fd5af463d517c77`.
- At this point in the timeline, workflow run `50794144124` stopped with `action_required`; it was later superseded by owner-approved successful run `50800556172`.
- Phase 01 was blocked at that point; it was subsequently accepted as PASS after all gates completed. No historical security finding remains in the standalone frontend graph.

## 2026-12-21 — Owner decision on remaining gates

- Owner accepted the legacy separation, standalone Angular 22 structure, and completed security modernization; no further Phase 01 dependency updates or full audit are authorized unless final CI identifies a concrete new issue.
- OpenFreeMap remote endpoint/tile reachability, actual rendering, attribution/provider terms, and outage fallback are moved to Phase 03 `phases/03.md`. The remote rendering result remains UNVERIFIED.
- Current-head Actions run `50796460669` on `a163b03c6ab8ce7d3a613c3013d244309028e8cd` remains `action_required` before jobs. Owner approval is required before merge eligibility can be assessed.

## 2026-12-21 — Phase 01 accepted

- Owner-approved GitHub Actions run `50800556172` succeeded on `b6a98abc2f23693e5498f1e1b30507192029cad6`; both build/test and Compose/PostGIS jobs passed.
- All Phase 01 gates are satisfied; status is PASS. OpenFreeMap reachability, actual remote rendering, attribution/provider terms and outage fallback remain explicitly deferred to Phase 03.
- PR #22 is authorized for normal merge commit integration. After verifying the merge, delete the integrated Phase 01 branch and start Phase 02 from refreshed `main`.
