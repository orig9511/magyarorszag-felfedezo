# Phase 05 — Known issues

**Status:** PARTIAL; no live source ingestion or production publication is authorized by this checkpoint.

- **PHASE05-ADMIN — No HTTP moderation or snapshot administration.** Internal moderation decisions require an active `moderator` or `system_admin` membership, but no HTTP route exists and MFA/session enforcement is deferred to Phase 06.
- **PHASE05-SOURCE — Source authorization is incomplete.** Per-field consent/privacy checks and real robots-policy evaluation are unavailable. Network fetch remains disabled; no real source has been used.
- **PHASE05-R2 — Remote storage is not implemented.** The storage interface and filesystem adapter are tested locally; no S3/R2 adapter, credentials, or remote verification exists.
- **PHASE05-SNAPSHOT-IMMUTABILITY — Snapshot API values are not read from the stored manifest.** POI/event query membership and cache version switch atomically, but row values are serialized from current database tables. Do not perform in-place edits to published rows until immutable-manifest serving or versioned-row reads are implemented.
- **PHASE05-TIMEZONE — IANA zone identity is not retained when a source supplies only an offset.** The occurrence preserves UTC or its fixed offset; source-specific timezone identity requires parser contract work.
- **PHASE05-CATEGORY — Imported events currently use `uncategorized`.** Category taxonomy mapping is not implemented.
- **PHASE05-STALE — Stale threshold is a fixed 14 days.** Attempt-count-aware staleness and source-specific TTLs are not implemented.
- **PHASE-CI — Runs 50844604337 and 50848819038 require owner approval.** Both ended `action_required` before any job started; the owner must approve the GitHub Actions runs. No restriction was bypassed.
- **OPS-001 — Compose smoke remains unverified.** Local Compose plugin is unavailable; Phase 05 did not alter Compose configuration.
- **TEST-001 — VSTest reports its existing `VSTEST_ARTIFACTS_DIRECTORY` fallback notice.** Tests passed; durable runner logs were not retained.
