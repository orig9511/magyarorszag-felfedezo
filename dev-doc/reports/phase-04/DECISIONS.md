# Phase 04 decisions

1. **Keep the worker and outbound fetch disabled by default.** Source approval, required legal/attribution/robots metadata, budget, HTTPS, and exact host allowlisting are checked before fetch.
2. **Use fixtures for pipeline tests.** Tests use in-memory payload handlers and synthetic events; no third-party source is contacted.
3. **Persist only to raw-import and staging tables.** Public POI/event publication is not performed by the worker.
4. **Enforce idempotency and active-record dedupe in PostgreSQL.** Unique indexes handle concurrent workers; quarantined records are retained outside the pending-record uniqueness filter.
5. **Do not expose admin HTTP routes without authentication.** Source/run query services are internal only until a real authentication and authorization design is available.
6. **Keep paid adapters inert.** Firecrawl and Playwright interfaces fail closed and make no external or paid call.
