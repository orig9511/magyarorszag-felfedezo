# Phase 01 — Backend foundation and legacy dependency separation

**Status: PASS.**

**Branch:** `phase/01-backend-foundation`

**PR:** #22; authorized for normal merge commit integration after the report-only update is pushed and its workflow succeeds. No Phase 02 work has started.

**Baseline:** integrated `main` commit `bd8c9f9c4af1a1f704534ab2ce1054654aab06b6`.

**Implementation commit:** `0d9f33d56fa801ce29c0c493a925b580c5ac5b95`.

**Final code Actions:** run `50800556172` succeeded on `b6a98abc2f23693e5498f1e1b30507192029cad6` (both `build-and-test` and `postgis-compose-smoke` passed).

**Legacy reference:** complete 96-file NestJS tree verified at `bd8c9f9c4af1a1f704534ab2ce1054654aab06b6`; use `git show <sha>:apps/backend/<path>`.
**Runtime:** Linux, Node v26.13.1, npm 11.20.0. .NET source is unchanged from the previously verified foundation.

## Delivered

- Removed the legacy NestJS source, its active Docker Compose file, root workspace dependency declarations, and shared root lockfile. The historical branch/commit history is retained; no backend files were modified before removal.
- Made `apps/frontend` a standalone npm project with its own clean `package-lock.json`; root scripts delegate to the frontend. `npm test` now runs the actual 38 logic tests rather than a production build. No repository-wide lint configuration was introduced.
- Migrated Angular 21 to Angular 22 with the Angular CLI update path, replaced the incompatible `lucide-angular` integration with `@lucide/angular`, and retained MapLibre 5.24.2.
- Added explicit GeoJSON type imports and corrected the Node test loader's MapLibre module stubs for TypeScript 6 interop.
- Updated `AGENTS.md`, the repository contract, Phase 01 instructions, README, execution manifest, PR-facing reports, and dependency history to identify the legacy source SHA and active project boundaries.

## Verification

| Check | Result |
|---|---|
| `cd apps/frontend && npm ci --no-audit --fund=false` | PASS; clean install, 328 packages |
| `cd apps/frontend && npm run build` | PASS; Angular production build; initial bundle 459.70 kB. Existing non-ESM optimization warnings for MapLibre, qrcode, polygon-clipping remain. |
| `cd apps/frontend && npm test` | PASS; 38 passed, 0 failed/skipped |
| `cd apps/frontend && npm audit --json` | PASS; 0 info/low/moderate/high/critical findings |
| Playwright desktop fixture smoke (1440×900) | PASS for landing content, rendered fixture county SVG, navigation to `/explore?county=fixture-budapest`, and county/geometry fixture API responses (200) |
| Playwright mobile fixture smoke (390×844) | PASS for landing and explore routes; no horizontal overflow |
| Diff code review | PASS; no actionable findings reported |
| External MapLibre style | UNVERIFIED and deferred to Phase 03; browser DNS could not resolve `tiles.openfreemap.org`. No remote tile success is claimed. |
| Local secret scan | No dedicated secret-scanning tool is exposed; manual added-diff scan found no common credential/private-key patterns. No `.env` file was added. |
| .NET build/format/tests and package audit | Previously verified PASS (21 tests); not rerun because no .NET source/build input changed |
| PostGIS Compose smoke | Previously verified PASS on runner run `50777590946`; active `compose.yaml` is unchanged. Not repeated. |
| Final GitHub Actions | PASS: run `50800556172` on `b6a98abc2f23693e5498f1e1b30507192029cad6`; both jobs and every step succeeded, including dependency audit, Angular build/tests, .NET build/format/tests/advisory scan, and Compose/PostGIS smoke. |
| Lint | No lint target/configuration exists; none was added. |
| PDF reports | Not generated; PDF tooling is unavailable. Markdown/JSON are authoritative. |

The fixture API was a temporary local test server, not an ASP.NET integration test. No production deployment, external scraping, paid service activation, database migration, or database write was performed.

## Disposition and remaining gate

The owner accepted the legacy separation, standalone Angular 22 structure, and completed security modernization. Actions run `50800556172` completed successfully on the application code head, all required gates are green, and the fixture browser smoke and review gates are satisfied. **Phase 01 is PASS**. OpenFreeMap reachability/rendering, attribution/provider terms, and outage fallback are explicitly assigned to Phase 03; no tile-rendering success is claimed for Phase 01. The report-only completion update must also finish its workflow before merging.

## Rollback

No database changes require rollback. The legacy backend remains recoverable from the recorded Git history. Revert the unmerged Phase 01 commit(s) if the change is declined; retain branch and history until the owner decides otherwise.
