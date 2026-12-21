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
