# Data Engine & sourcing specification
## 1. Pipeline
`approved DataSource` → `scheduler` → `fetch adapter` → `raw immutable reference` → `parse` → `normalize` → `geocode` → `exact + fuzzy dedupe` → `quality gate` → `quarantine/moderation` → `approved publish` → `versioned snapshot`.
Separate .NET Worker Service process; no public network endpoints, shared contracts, no hidden one-off cron scripts.
## 2. Source registry
Source fields per DATABASE_SCHEMA: API/RSS/ICS/static HTML/JSON-LD; Firecrawl/Playwright *optional paid/expensive* adapter disabled by default. status DRAFT/PENDING_APPROVAL/APPROVED/SUSPENDED/BLOCKED. Activation requires source URL, exact permitted scope, licence/ToS, rate limit, robots evaluation, data fields, attribution, owner, budget, regional relevance. Public availability is not legal permission to scrape/reuse.
Default `enabled=false`, `networkFetch=false`; Phase04 tests with fixtures only. No live Jegy.hu/Cooltix/Eventim scrape without owner-and-legal gate; source robots policy and contract must be checked first. Avoid bypassing login/paywalls, bot protections; user data not ingested without consent.
## 3. Job semantics
`sourceId + scheduledWindow + configVersion` idempotency key; bounded concurrency per host; timeout (example 15s), bounded retries with exponential backoff+jitter, circuit breaker after repeated failures, 429/Retry-After respect, max payload size/content type, strict outbound allowlist and DNS/IP SSRF protection, redirects revalidated. Cancellation/shutdown safe; leases and completion atomic.
Never accept target URLs direct from untrusted queue without validation. Track requests, bytes, duration, parsing errors, rejected/duplicate/approved, estimated price in scrape_runs. Secrets injected runtime, redact URLs/tokens and PII.
## 4. Normalization
UTF-8, HU diacritics + normalized title for candidate comparison, original preserved; geocode source and confidence; venue + lat/lon required for map; event date timezone and occurrence identity; image licence and source attribution; uncertain date/venue → quarantine. Differentiate cancelled/postponed/rescheduled and recurring dates.
## 5. Duplicate policy
Exact: sourceId/externalId, normalized URL, content hash. Fuzzy: title similarity + geo proximity + occurrence time ± tolerance + venue and organizer. Only high confidence pair enters candidate match; uncertain never auto-merge. Idempotent import with transaction/race test, provenance all sources retained. Run same fixtures twice → stable canonical and occurrence counts. Event with three dates is one canonical event, three occurrences.
## 6. Data lifecycle
Past occurrences hidden from public map according to publish policy, no accidental delete of entire canonical event if future occurrences remain. Source unavailable does not instantly delete; mark stale, require TTL + attempts; tombstones/versioned history and audit, GDPR erasure separate workflow. Invalid venues/POI quarantined; semantic quality != legal approval.
## 7. Publication
Build snapshot from approved canonical entities only. Generate version `v<timestamp>-<hash>`, manifest with checksums and expiry/lastUpdated/source; upload to private S3-compatible R2 or local filesystem adapter; verify; **atomically** replace current pointer; failed publish must preserve last known-good. No map request to scraper; snapshot expiry banner and API fallback; client cache keyed version; no individual POI polling per tile. Snapshot format bounded region/category and viewport; do not pre-generate combinatorial 20 counties × all dates. Use PostGIS query for dynamic filters with cache.
## 8. Required tests
Fixtures: duplicate across 2 sources, timezone DST, recurring event, cancelled event, missing location, poisoned URL SSRF, huge page, 429 retry, budget cap, malicious HTML, corrupted image; 2 workers race; false-positive dedupe guard, stale source not immediate hard-delete; snapshot partial upload failure retains previous version.
