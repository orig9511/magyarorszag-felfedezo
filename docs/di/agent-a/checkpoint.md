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
