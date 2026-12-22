# Agent A checkpoint

## DI-00 — static inventory complete, coordination pending

- Branch: `feature/di-data-intelligence`. Integration HEAD verified through GitHub at `61cf5b70ed4db96534fd774782f0b27097b7d55c`. GitHub compare reports one commit ahead of `923876c7067b2e60f4b1f6237c3209f88401c0f0` and zero behind. The sole delta is the Master Plan, read in full.
- Cloud checkout is clean at `bd8c9f9c4af1a1f704534ab2ce1054654aab06b6`, 32 commits behind. `git ls-remote origin refs/heads/integration/momap-2-phase-02-07 refs/heads/feature/di-data-intelligence` failed (128, proxy unavailable). Direct retry without proxy variables failed (128, DNS). Implementation baseline and publication use the GitHub connector. The Cloud checkout is preserved.
- CI: GitHub push workflow run [51144135268](https://github.com/orig9511/magyarorszag-felfedezo/actions/runs/51144135268) succeeded at the exact integration SHA. The existing workflow matches integration/main pushes and PRs targeting main. PR [#22](https://github.com/orig9511/magyarorszag-felfedezo/pull/22) remains open with a historical `action_required` gate per the repository reports. No exact Agent B ready SHA was identified in the open PR results. Gate 1 remains blocked on peer readiness, and full cross-review is NOT RUN.

| Area | Verified inventory and remaining work |
| --- | --- |
| Acquisition | `services/Momap.DataEngine/Ingestion/EventAdapters.cs` implements JSON API, RSS, ICS, JSON-LD and JSON-LD embedded in HTML. `SafeSourcePayloadFetcher.cs` implements HTTPS, pinned DNS checks, bounded size/time/redirects and transient retries. External adapters are disabled. Configurable CSS selectors, pagination, sitemap, conditional requests and explicit source request pacing are gaps. |
| Source approval and scheduling | `SourcePolicy.cs`, `Worker.cs` and `EfIngestionStore.cs` require enabled/approved reviewed sources, legal metadata, robots policy and configured budgets. Worker has bounded parallel polling; pipeline serializes by origin host. The budget counts runs, and does not reserve individual retry/redirect requests atomically. Separate rights and durable job leases are gaps. |
| Schema and staging | `MomapDbContext.cs`, `Entities/IngestionEntities.cs` and the existing migrations define source approvals, scrape runs, raw imports and staging. `RequireApprovedSources` and `AddIngestionIdempotencyConstraints` enforce key invariants. Pipeline stages results and stores immutable raw bodies by SHA-256. Invalid records are retained for review. |
| Dedup and lifecycle | `EventNormalizer.cs` produces exact fingerprints; the EF store enforces unique pending records. `Publication/EventQualityService.cs` supplies fuzzy review, moderation/audit, recurrence attachment and lifecycle handling. Publication migrations include `Phase05QualityPublication` and `AllowStaleOccurrenceLifecycle`. |
| Snapshots | `Publication/SnapshotPublisher.cs` and `SnapshotStorage.cs` handle versioned, checksummed publication and last-known-good rollback. The Phase 05 report records that the viewport APIs filter by snapshot inclusion and serialize live database rows. |
| Tests | `tests/Momap.UnitTests/DataEngineTests.cs`, `PublicationTests.cs` and `tests/Momap.IntegrationTests/DatabaseMigrationTests.cs` cover deterministic engine fixtures, publication and database constraints. This session has no dotnet on PATH (`command -v dotnet`, exit 1), so independent .NET verification is BLOCKED. |

## Agent B handoff

Please identify the owner-approved contract PR and designated migration writer and share the first ready platform commit SHA. Proposed sequencing: add opt-in source capabilities and split access, extraction, storage and republication rights before enabling discovery probes; coordinate job/lease schema and validator persistence next; preserve existing staging and viewport compatibility. Keep incomplete legacy rights fail-closed for new capabilities. Agent A can advance private acquisition/parser and validation logic independently. No shared contract changes have been applied.

## Next action

Start dependency-free DI-01 work inside DataEngine. Verify locally with `dotnet build Momap.sln --no-restore -warnaserror` and `dotnet test tests/Momap.UnitTests/Momap.UnitTests.csproj --filter FullyQualifiedName~DataEngineTests` when an exact-baseline checkout and .NET 10 are available. AngleSharp requires a dependency/security review and reproducible lockfile restore.

## DI-01 — partial, runtime verification blocked

- Candidate code and fixture SHA: `9ab0fbc2ebce10b9feb23caf191fa39c0b4f5788`. The only runtime change is in `services/Momap.DataEngine/Ingestion/SafeSourcePayloadFetcher.cs`. Tests added in `tests/Momap.UnitTests/DataEngineTests.cs`.
- Conditional HTTPS GET uses ETag and Last-Modified with an in-memory cache keyed by source ID and exact request URI. It holds at most 32 entries of at most 128 KiB each. Responses with `no-store` or `Vary` are excluded. A valid 304 returns the matching bytes through the existing pipeline, preserving raw content hashing and staging semantics. An unmatched 304 fails closed. The transport disables shared cookies and proxy fallback and maps body-read deadlines to the existing timeout code.
- **PASS (static)**: published candidate comparison against the exact integration SHA lists only the checkpoint, transport and fixture changes. Changed source/test text passed final newline and trailing whitespace checks.
- **BLOCKED**: `dotnet build Momap.sln --no-restore -warnaserror` and `dotnet test tests/Momap.UnitTests/Momap.UnitTests.csproj --filter FullyQualifiedName~DataEngineTests` both returned 127 (`dotnet: command not found`). The commands were attempted in the available stale checkout and did not execute against the candidate. GitHub returned zero push or PR workflow runs at the candidate SHA. Baseline CI success is independent evidence.
- **NOT RUN**: no live source was fetched. DI-02 through DI-08 and the cross-review gates remain pending. Gate 1 is blocked on an exact Agent B ready SHA.
- **Next**: check out the candidate on a .NET 10 runner, restore with `dotnet restore Momap.sln --locked-mode`, then build and run the focused suite. Resume DI-01 with reviewed AngleSharp dependency and lockfile, configurable CSS extraction, bounded pagination and sitemap traversal, and per-source pacing. Persistent validator state and shared scheduling/rights changes need the Agent B contract handoff. [Draft PR #23](https://github.com/orig9511/magyarorszag-felfedezo/pull/23).

## DI-01–DI-04 continuation

- Branch: `feature/di-data-intelligence`, draft PR [#23](https://github.com/orig9511/magyarorszag-felfedezo/pull/23). Resumed from `7f4263cf75a3f8104e37526a2fb81ae6c3bbd319`. Code and fixtures verified at `06db98b071e92d3c4da4ddd0e7cffe03f86dc9ba`. Integration base: `61cf5b70ed4db96534fd774782f0b27097b7d55c`.
- **DI-01:** Implemented configurable municipal HTML extraction using AngleSharp 1.11.3, same-origin/path pagination and sitemap traversal, document/request limits, and pacing of redirects and retries. Existing adapters and bounded HTTP validators are reused. The NuGet advisory scan reported no findings. The GitHub advisory returned for AngleSharp affects versions below 1.5.0. Playwright and paid adapters remain disabled in production.
- **DI-02:** Reused the approved source registry and existing run idempotency, with opt-in scheduling windows and separate rights checks for municipal profiles. Added a passive sitemap discovery command that emits deduplicated pending candidates with source evidence. Durable candidates, production rights management, live probes, and cross-worker scheduling/reservation await the approved shared contract.
- **DI-03:** Added SubscriptionBatch JSONL export/import, version and content checks, expiry, bounded file I/O, literal field provenance, atomic no-overwrite proposal storage and replay/conflict tests. Local mode uses an explicitly supplied provider. API mode has no active provider and incurred EUR 0. Shared jobs, budget ledger, and moderation integration await the approved contract.
- **DI-04:** Added Budapest wall-time normalization, GeoRSS coordinates, bounded daily/weekly ICS recurrence, review quarantine for cancellations/reschedules/unsupported rules, and a fix that keeps a canonical event active while another occurrence is still underway. Reused the staging, duplicate review and snapshot flow. Source-driven cancellation and rescheduling of existing published occurrences, external geocoding, and immutable snapshot API representation remain pending. No new migration or public API contract was added.
- Usage and bounds: [offline tools](offline-tools.md). Code lives under `services/Momap.DataEngine`. Tests changed in `tests/Momap.UnitTests` and `tests/Momap.IntegrationTests/DatabaseMigrationTests.cs`. No live sources, production data or paid provider were used.

### Environment and exact verification

The original Cloud checkout was preserved. No existing SDK or setup script supplied the pinned version. `global.json` requires `10.0.405`. The workspace-local official SDK install and separate Git checkout succeeded through approved network execution after the sandbox proxy returned curl exit 7. Standard Docker Compose startup failed with exit 1 during layer materialization because the managed VFS daemon exhausted storage. The same pinned PostGIS filesystem was exported using Crane 0.20.6, imported as a single local layer, and run in a disposable loopback-only container. GitHub returned no push/PR workflow runs for the original checkpoint, consistent with the integration-target workflow filters.

| Exact command or evidence | Result |
| --- | --- |
| `dotnet --version` | PASS, exit 0, 10.0.405 |
| `dotnet restore Momap.sln --locked-mode` | PASS, exit 0 |
| `dotnet list Momap.sln package --vulnerable --include-transitive --no-restore` | PASS, exit 0, no advisories returned by the configured source |
| `dotnet build Momap.sln --no-restore -warnaserror -m:1` | PASS, exit 0, 0 warnings and 0 errors |
| `dotnet test Momap.sln --no-build --no-restore -m:1` with `MOMAP_TEST_DB` and `ConnectionStrings__Momap` pointing to loopback `momap_test_di_agent_a` | PASS, exit 0, 54 unit + 23 PostGIS integration + 8 contract tests |
| `dotnet services/Momap.DataEngine/bin/Debug/net10.0/Momap.DataEngine.dll discover-sitemap <fixture> https://city.example.test/sitemap.xml` | PASS, exit 0, pending candidate and four pending rights |
| `dotnet services/Momap.DataEngine/bin/Debug/net10.0/Momap.DataEngine.dll batch-export …` followed by two `batch-import …` runs | PASS, exit 0, one accepted proposal then zero on replay. Synthetic inputs and results in `/workspace/scratch/momap-offline-8hRy9N` |
| `git diff --check 7f4263cf75a3f8104e37526a2fb81ae6c3bbd319 06db98b071e92d3c4da4ddd0e7cffe03f86dc9ba` | PASS, exit 0 |

### Gate 1 independent review

Reviewed Agent B [draft PR #24](https://github.com/orig9511/magyarorszag-felfedezo/pull/24) at exact commit `50ca62b84c76f439a6f63528efd1e63a7b39f724` in a detached checkout. No peer files or branch changed.

- **PASS:** locked restore, warnings-as-errors build and `dotnet test Momap.sln --no-build --no-restore -m:1` against separate loopback database `momap_test_di_agent_b`. Results were 33 unit, 22 PostGIS integration and 8 contract tests. Existing public viewport and snapshot publication/rollback assertions passed.
- **PASS:** `npm ci && npm test && npm run build` in `apps/frontend`. All 38 frontend tests passed. The build had three existing CommonJS warnings. A headless Playwright smoke at 1280 and 390 pixels verified all three `/admin/demo` tabs, disabled mutations, €0 AI budget, and zero attempted API or external requests. The first mobile assertion ran before Angular updated the DOM. The rerun waited for the selected tab.
- **BLOCKED, release criterion:** with the exact peer API running on loopback, `curl` returned HTTP 200 for `/api/v1/counties` and HTTP 404 for `/api/access/session`, `/api/v1/admin/sources`, and `/api/v1/admin/review`. The expected authenticated login/session, scoped source management and moderation flows were unavailable, consistent with the fixture-only handoff. No Gate 1 PASS is claimed.
- **Next:** owner approves the shared contract and designated schema writer. Agent B implements the authenticated flows after its ADR-016 gate, then publishes a ready SHA for retesting. Both agents must provide exact-SHA evidence and applicable CI must be green before Gate 1 can pass. DI-05–DI-08 were not started in this continuation.
