# Phase 05 changelog

- Added duplicate candidate review with explicit moderator merge/add-occurrence decisions and audit records.
- Added event occurrence cancellation, expiration, and stale-data soft lifecycle transitions.
- Added local versioned snapshot manifests, checksums, atomic current-version switching, and verified rollback.
- Made public POI/event map queries honor published snapshot membership and expose the snapshot cache version.
- Added additive database constraints for review uniqueness, event lifecycle values, provenance uniqueness, and a single published snapshot.
- Kept live sources disabled; no R2 adapter, remote database, admin endpoint, or production deployment was activated.
