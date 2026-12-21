# Phase 04 changes

- Implemented the standalone, default-disabled .NET worker and bounded source scheduler.
- Added API JSON, RSS/XML, ICS, JSON-LD, and HTML JSON-LD parsing with validation and quarantine.
- Added HTTPS host/DNS allowlisting, private IP and redirect checks, request limits, 429/5xx backoff, cancellation, and per-host serialization.
- Added immutable local raw payload storage, staging records, run counters, monthly budgets, and race-safe idempotency/dedupe constraints.
- Added disabled Firecrawl/Playwright interfaces and safe internal source/run queries.
- Added worker configuration and local development instructions; no external source or paid adapter was activated.
- Enabled the existing build/test workflow for pushes to the integration branch.
