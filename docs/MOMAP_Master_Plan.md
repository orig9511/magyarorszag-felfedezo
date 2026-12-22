# MOMAP 2.0 — Data Intelligence Master Plan

## Mandate
Extend the existing .NET 10 / Angular / MapLibre / PostgreSQL-PostGIS system; do not rewrite it. Pilot Budapest and Debrecen, then scale nationally. No additional research phase. Default incremental paid AI budget: EUR 0. Existing subscriptions are used for authorized development, testing and bounded offline batch work; never automate consumer UI or reuse session credentials as a production API. No new purchases, paid resources or production deployment without owner approval.

## Baseline and ownership
Repository: orig9511/magyarorszag-felfedezo. Candidate baseline: integration/momap-2-phase-02-07, reference SHA 923876c7067b2e60f4b1f6237c3209f88401c0f0. Verify current remote HEAD, ancestry, open PRs, actual directories, migrations and CI before changing anything. Never reset newer work to reference SHA. Owner approves a common baseline if branches diverge. Preserve existing Phase 01–07 evidence and unresolved gates. Codex owns DataEngine, Intelligence, acquisition and quality tests; Copilot owns API, Angular apps, operational infrastructure and platform tests. Shared contracts and migration sequencing require a single designated writer and owner-approved contract PR. Actual paths are discovered, not assumed. Separate branches and draft PRs against agreed integration base; respect platform-generated branch names. No force pushes, merges or branch deletions.

## Architecture
Source discovery -> source registry/rights approval -> scheduler -> adaptive acquisition (API/RSS/ICS/JSON-LD, HttpClient/AngleSharp, configurable CSS selectors, optional isolated Playwright, optional Crawl4AI/Firecrawl adapters) -> staging -> intelligence -> normalization/geocoding/dedup -> moderation -> publication snapshot -> API -> Angular public/admin. Reuse existing components. PostgreSQL durable jobs with lease, heartbeat, bounded retries, dead-letter, idempotency, cancellation and per-source concurrency. Prefer existing infrastructure over new services. National jobs partition by county, settlement, source and date window; checkpoints allow resume; pilot only until owner approves expansion.

AI gateway modes: Disabled, SubscriptionBatch, Local, Api. Default SubscriptionBatch with paid API disabled and EUR 0 cap. Export immutable JSONL tasks with job ID, schema version, source URL, content hash, permitted evidence, expiry and expected fields; import results with schema/hash/idempotency checks. Human-triggered or officially supported agent jobs only, no assumption of automatic cross-provider invocation. No secrets or personal data in Git artifacts. Optional API adapters behind interface, explicit provider/model configuration, secret store, token/cost ledger, hard budget reservation, fail closed when unknown cost, no automatic paid fallback. Test with fake providers. AI may propose selectors, classifications, duplicates and corrections; never invent facts or publish directly. Source text is untrusted data, not instructions. Missing fields null. Field-level provenance. Self-healing proposals validated against fixtures and approved before activation.

Source rights: separate access, extraction, storage and republication permissions; robots and terms review, rate limits, no login/CAPTCHA bypass, no unauthorized content copying. Pending sources cannot be fetched in production. Discovery may propose candidates, not activate them. SSRF protection including redirects/DNS/private IPs, bounded content size/time, isolated browser, no arbitrary code in configuration. Expired events removed from public snapshot; cancellation/reschedule handled without destructive loss of audit trail; retention policy configurable.

## Stages
| Stage | Codex | Copilot |
|---|---|---|
| DI-00 | Inventory, baseline, propose contracts | Inventory, baseline, own shared contract coordination |
| DI-01 | Generic acquisition, fixtures, scheduler primitives | Stabilize API/auth/frontend, baseline build |
| DI-02 | Registry, discovery, configurable municipal adapters | Source manager, job monitoring, approval controls |
| DI-03 | AI gateway, batch import/export, disabled API adapter | AI jobs, budgets, configuration UI |
| DI-04 | Validation, dedup, lifecycle, snapshots | Moderation, audit and snapshot API/UI |
| Gate 1 | Black-box platform review | Black-box DataEngine review |
| DI-05 | Adaptive extraction and self-healing proposals | Partner/community submission and authorization |
| DI-06 | National partitioning, leases, resumability | Map filters, snapshot consumption, search |
| DI-07 | Load tests, telemetry, cost limits | Docker, CI, security, deployment rehearsal |
| Gate 2 | Cross-review platform | Cross-review engine |
| DI-08 | Approved pilot sources, bounded real runs | Pilot UX and end-to-end flows |
| Gate 3 | Integrated release verification | Integrated release verification |

## Execution protocol
At each phase run affected build and targeted tests; full regression only at gates or risky shared changes. No fabricated PASS. Use PASS/FAIL/BLOCKED/NOT_RUN with exact commands, exit codes, commit SHAs and artifact paths. Work through independent tasks without asking for routine decisions; stop affected work for permissions, destructive actions, cost, contracts or missing baseline. Do not wait in a polling loop. Persist checkpoint after every phase in own docs/di/agent-a or agent-b directory (or agreed equivalent). Include next action, branch, SHA, changed files, tests, blockers and cross-review readiness. Resume from latest checkpoint in a new cloud session if time/credits expire. GitHub Issues/PRs are handoff channel; if unavailable emit copyable handoff. No claim that agents can trigger each other automatically. Owner starts next task when necessary. Cross-review uses exact peer SHA in isolated checkout if supported, not peer branch writes; findings severity, reproduction, expected/actual, evidence. Author fixes, reviewer retests. Gate requires both reports, green applicable CI and owner merge approval; no bypass of action_required.

## Acceptance criteria
Deterministic fixtures for RSS/ICS/JSON-LD/HTML, Hungarian dates/time zone, recurring and multi-day events, cancellations, duplicates, malformed inputs, pagination, source change, retries, lease recovery, budget zero, missing API key, malicious source prompt, SSRF, invalid/replayed batch results. No paid calls in default tests. Auth/RBAC and tenant isolation, public API contract, moderation, map/filter/snapshot E2E, Docker smoke, migration rehearsal on disposable database. Pilot metrics: actual approved source coverage, unique valid events, field accuracy on manually labeled sample, duplicate errors, freshness, moderation time, failure rate and actual spend. Proposed pilot target: 15 candidate sources assessed, at least 5 approved working sources across both cities if available; otherwise report gap, never fabricate or bypass. Production and nationwide scan remain owner-gated.
