# Phase 05 — Data quality and publication

**Status: PARTIAL.** Deterministic staging review, fuzzy duplicate candidates, auditable moderation decisions, event lifecycle handling, and local versioned snapshots are implemented. The final Phase 05 code passed its local .NET and PostGIS checks. Live sources, authenticated admin HTTP routes, remote object storage, and GitHub Actions remain unverified or blocked.

**Branch:** `integration/momap-2-phase-02-07`
**Base checkpoint:** `ed73d73bbe44dc0609b387e8b492b939605d67d6`
**Phase 05 code checkpoint:** `537c966f22bc8ca0acefddcf95b0d37fac95576a`
**Database:** isolated `momap_test_phase05_v13`, loopback port `55440`, pinned PostGIS 17-3.4 container
**External requests:** 0

## Delivered

- Added serialized event-quality review with title, occurrence-time, and geographic duplicate candidates. Similar records enter a review queue; no fuzzy pair is auto-merged.
- Added explicit moderator decisions (`approve`, `approve_as_new`, `merge`, `add_occurrence`, `reject`) with active membership checks, source license/attribution/legal metadata checks, transactional persistence, and audit records. Candidate merges must select an identified event; distinct recurring dates can be attached as new occurrences.
- Added lifecycle status constraints and soft transitions for expired, stale, cancelled, postponed, and invalid occurrences. Expired and stale history is retained; the worker withdraws stale upcoming occurrences after 14 days without verification.
- Added a local filesystem snapshot storage interface, deterministic content manifests with all source provenance, SHA-256 checksums, transactional current-version switching, and checksum-verified last-known-good rollback. Failed storage writes leave the active snapshot unchanged.
- Added a partial unique database index ensuring exactly one current published snapshot, plus unique open review and event-source occurrence constraints.
- Public POI and event viewport APIs filter by the published snapshot membership and return its version as the client cache key. Without a published snapshot, existing published-row behavior is preserved.
- Documented snapshot directory configuration and current schema constraints. No R2 package, paid service, live source, or admin endpoint was enabled.

## Verification

| Check | Result |
|---|---|
| .NET build as part of full solution tests | PASS, no warnings or errors |
| .NET format | PASS |
| EF migration drift | PASS, no pending model changes |
| Unit tests | PASS, 33/33 |
| PostGIS integration tests | PASS, 22/22; fresh migration, concurrent review queue, duplicate review/merge, 3 occurrences, stale/expired lifecycle, snapshot publish/rollback/storage failure, and snapshot-filtered APIs |
| Contract tests | PASS, 8/8 |
| Git diff whitespace check | PASS |
| Local common-credential pattern scan | PASS, 20 changed files scanned; no matches |
| GitHub Actions for Phase 05 checkpoint | BLOCKED: run 50848819038 at `ad92fc0cd30e7fb8ee42ceb3eb8038a95e79c64e` ended `action_required` with zero jobs; owner approval required |
| GitHub Actions for Phase 04 | BLOCKED: run 50844604337 at `4465eab72d7a9b52fe6de06c11f8bf8f6b5bcaf0` ended `action_required` with zero jobs; owner approval required |
| Supabase, live sources, and R2 | NOT RUN; credentials/source authorization/remote storage are unavailable |

Commands: `DOTNET_ROOT=/tmp/dotnet10 /tmp/dotnet10/dotnet test Momap.sln --no-restore` with both `MOMAP_TEST_DB` and `ConnectionStrings__Momap` set to the redacted loopback connection for the fresh `momap_test_phase05_v13` database; `DOTNET_ROOT=/tmp/dotnet10 /tmp/dotnet10/dotnet format Momap.sln --verify-no-changes --no-restore`; `ConnectionStrings__Momap=<local design-time placeholder> /tmp/dotnet10/dotnet ef migrations has-pending-model-changes --project services/Momap.Infrastructure --startup-project services/Momap.Api`; and `git diff --check`.

The test runner emitted its existing `VSTEST_ARTIFACTS_DIRECTORY` fallback notice; all suites completed successfully. No durable runner logs were retained. No PDF tool was available, so the optional PDF reports were not generated.

## Remaining work

- **PHASE05-ADMIN:** no authenticated admin HTTP/API or MFA session layer exists. Internal moderation is not exposed until Phase 06 authorization is implemented.
- **PHASE05-SOURCE:** field allowlists, consent/privacy policy, robots verification, owner-approved source licenses, and live source authorization remain incomplete; external fetching stays disabled.
- **PHASE05-R2:** only local filesystem storage is implemented. No R2 adapter or remote storage failure mode was exercised.
- **PHASE05-SNAPSHOT-IMMUTABILITY:** snapshot membership is authoritative for map query inclusion, but the APIs currently serialize rows from the live database rather than reading the stored immutable manifest. Future in-place edits could change values under an existing version; immutable-manifest serving or immutable row versions is still required.
- **PHASE05-NORMALIZATION:** records without an IANA timezone retain a fixed UTC offset; category normalization defaults to `uncategorized`. Source-provided timezone/category semantics need further parser and review work.
- **PHASE04-CI:** GitHub Actions run 50844604337 requires owner approval before any job starts. Do not bypass this gate.

Rollback: revert the Phase 05 code checkpoint and the subsequent execution-state metadata commit. Migrations are additive; do not drop data-bearing objects in a database. The only modified database was an isolated `momap_test_*` instance.
