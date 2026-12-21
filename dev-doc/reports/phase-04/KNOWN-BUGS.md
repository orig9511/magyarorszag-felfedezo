# Phase 04 — Known issues

**Status:** PARTIAL; no live source ingestion is authorized by this checkpoint.

- **PHASE04-ADMIN — Authenticated HTTP admin endpoints are deferred.** Only a metadata-safe query service exists. Do not expose it through an unauthenticated API.
- **PHASE04-SOURCE-POLICY — Field-level source permissions, privacy/consent checks, and robots-policy evaluation are incomplete.** The worker must remain disabled and no live source may be enabled until these controls are in place and the source owner/license is approved.
- **PHASE04-QUEUE — Scheduler has no durable job queue, lease, or multi-host recovery protocol.** Current hourly idempotency is enforced per source in PostgreSQL.
- **PHASE04-CIRCUIT — Circuit breaker missing.** Exponential retry/backoff and per-host serialization exist, but persistent circuit breaking and configurable host rate limits do not.
- **PHASE04-PARSING — ICS recurrence/cancellation and generic HTML extraction are unsupported.** HTML processing only consumes bounded JSON-LD scripts.
- **PHASE04-PAID — Optional integrations disabled.** Firecrawl/Playwright interfaces intentionally remain disabled; no credentials, package, service, or paid call was introduced.
- **OPS-001 — Compose configuration was unchanged and was not retested in Phase 04.**
- **TEST-001 — VSTest reports its existing `VSTEST_ARTIFACTS_DIRECTORY` fallback notice.** Test results passed; no durable runner logs were retained.
- **CI-001 — Phase 04 GitHub Actions run is blocked for owner approval.** Run `50844604337` on commit `4465eab72d7a9b52fe6de06c11f8bf8f6b5bcaf0` has conclusion `action_required` and no jobs; the authorized next step is owner approval in GitHub Actions.
