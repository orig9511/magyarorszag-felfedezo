# Phase 05 decisions

- **Fuzzy candidates never auto-merge.** A moderator must explicitly select an identified canonical event to merge, or explicitly attach a new occurrence.
- **Low-quality or legally incomplete records cannot publish.** Source approval, legal basis, license URL, attribution, and appropriate robots status are required at decision time.
- **Lifecycle changes preserve history.** Expired, stale, cancelled, postponed, and invalid occurrences are hidden from public map queries rather than physically deleted.
- **Snapshot publication is local-first.** A checksum-protected filesystem manifest is written before the database current-version switch; failed uploads retain the previous current version. R2 remains unimplemented.
- **One published snapshot is enforced by a partial unique index.** Rollback verifies the retained manifest checksum before switching the current version.
- **Moderation stays internal until auth exists.** No unauthenticated admin endpoint is introduced; admin HTTP/MFA work remains Phase 06.
- **No live source is enabled.** Fixture/PostGIS evidence does not establish source license, owner permission, robots approval, or remote map/provider availability.
- **Status is PARTIAL.** Snapshot API reads currently filter membership but query row values from live tables, so immutable-manifest serving remains a required follow-up.
