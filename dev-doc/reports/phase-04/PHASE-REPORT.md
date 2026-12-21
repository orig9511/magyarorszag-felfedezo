# Phase 04 — Data Engine

**Status: PARTIAL.** The isolated .NET worker, source policy, bounded HTTPS transport, parsers, immutable local raw payload store, staging pipeline, database-backed idempotency, exact pending-record dedupe, and budget checks are implemented and tested. No external source was activated or fetched.

**Branch:** `integration/momap-2-phase-02-07`
**Baseline:** `b26ad1eaa0756f913ea0c88a27ad55f5f5e04588`
**Checkpoint:** `ed73d73bbe44dc0609b387e8b492b939605d67d6`.
**Previous phases:** Phase 02 and Phase 03 remain PARTIAL; their source-data, remote-map, generated-client, E2E, and CI blockers remain open.

## Delivered

- Replaced the worker shell with a polling hosted service and bounded parallel scheduling. Eligible sources must be enabled and approved; database source rows default disabled. The worker and network transport both default disabled.
- Added API JSON, RSS/XML, ICS, JSON-LD, and HTML-embedded JSON-LD adapters. XML external entities are prohibited; payload and item counts are bounded; malformed and invalid-timezone events are quarantined.
- Added exact event normalization/fingerprints, required venue/time/geographic validation, quality scores, staging-only persistence, and immutable SHA-256-addressed local raw payloads. The pipeline does not write public POI/event tables.
- Added explicit source approval metadata/budget gates, HTTPS-only host allowlisting, DNS resolution checks pinned into the socket connection callback, private/reserved-address rejection, redirect revalidation, bounded payloads/timeouts, 429/5xx backoff, and per-host serialization.
- Added monthly request/cost budget queries, run lifecycle counters, non-sensitive error codes, and structured logs that omit source URLs and exception messages.
- Added nullable per-source run idempotency keys and a filtered unique pending-staging fingerprint index. The database constraints prevent concurrent duplicate scheduled runs and accepted staging records while retaining quarantined records.
- Added a metadata-only internal query service for source and run summaries. It exposes host names rather than full source URLs and bounds run history queries.
- Added disabled Firecrawl and Playwright adapter interfaces. These adapters make no network or paid-service calls and are not accepted by the active source policy.
- Documented worker configuration and kept external fetching disabled in `.env.example` and appsettings.
- Extended the existing CI push trigger to the authorized integration branch so the checkpoint can be verified without creating an intermediate pull request.

## Verification

| Check | Result |
|---|---|
| .NET restore | PASS |
| .NET build | PASS, 0 warnings and 0 errors |
| .NET format | PASS |
| EF migration drift | PASS, no pending model changes |
| Unit tests | PASS, 32/32 |
| PostGIS integration tests | PASS, 17/17; includes fresh migrations, simultaneous run/staging uniqueness races, and monthly request/cost budget checks |
| Contract tests | PASS, 8/8 |
| .NET dependency advisory check | PASS, no vulnerable packages reported |
| External source requests | NOT RUN; fixture HTTP handlers only |
| GitHub Actions on this checkpoint | BLOCKED: run 50844604337 at `4465eab72d7a9b52fe6de06c11f8bf8f6b5bcaf0` ended `action_required` before any jobs; owner approval is required |
| Compose smoke | NOT RUN; Compose configuration was unchanged |

Commands: `DOTNET_ROOT=/tmp/dotnet10 /tmp/dotnet10/dotnet restore Momap.sln --force-evaluate`; `DOTNET_ROOT=/tmp/dotnet10 /tmp/dotnet10/dotnet build Momap.sln --no-restore -warnaserror`; `DOTNET_ROOT=/tmp/dotnet10 /tmp/dotnet10/dotnet format Momap.sln --verify-no-changes --no-restore`; `DOTNET_ROOT=/tmp/dotnet10 /tmp/dotnet10/dotnet test tests/Momap.UnitTests/Momap.UnitTests.csproj --no-build --no-restore`; and `DOTNET_ROOT=/tmp/dotnet10 /tmp/dotnet10/dotnet list Momap.sln package --vulnerable --include-transitive`.

The full suite ran as `MOMAP_TEST_DB=<redacted loopback connection> ConnectionStrings__Momap=<same connection> DOTNET_ROOT=/tmp/dotnet10 /tmp/dotnet10/dotnet test Momap.sln --no-build --no-restore` against a fresh `momap_test_phase04_v6` database on loopback port `55440`, using pinned PostGIS image `postgis/postgis:17-3.4@sha256:d0b5a6ecab18997637f55a83cb4a9467391de5645916cfa1b6f2a8d19eee7be5`. The ephemeral test password is not recorded. VSTest emitted the existing `VSTEST_ARTIFACTS_DIRECTORY` fallback notice; no durable test-log artifact was retained.

## Remaining work and blockers

- **PHASE04-ADMIN — No authenticated HTTP admin routes yet.** The internal read-query service exists, but exposing source/run management over HTTP must wait for real authentication and organization-scoped authorization; no unauthenticated admin endpoint was added.
- **PHASE04-SOURCE-POLICY — Live-source authorization remains incomplete.** Network fetching stays off by default. Per-source field allowlists, explicit consent/PII handling, and actual robots-policy evaluation must be completed before any live source is enabled.
- **PHASE04-QUEUE — No durable job queue or lease/recovery protocol.** The worker polls approved sources and records runs; multi-host scheduling/lease ownership and recovery from process termination remain future work.
- **PHASE04-PARSING — Adapters provide bounded fixture-tested formats, not a complete vendor-specific ingestion contract.** ICS recurrence/cancellation and broad HTML extraction are not implemented; HTML is JSON-LD-only.
- **PHASE04-CIRCUIT — Circuit breaker missing.** There is bounded retry and host serialization, but no persistent circuit breaker or configurable per-host rate-limit window.
- **PHASE04-E2E — Live source unverified.** No live source or paid adapter was exercised; no external scraping permission was assumed.
- **PHASE04-CI — GitHub Actions run 50844604337 requires approval.** It stopped as `action_required` with zero jobs; no approval restriction was bypassed.
- No HTTP server was added to the worker. The internal query service is not an authentication substitute.

## Decisions and rollback

- Preserve strict disabled-by-default behavior: `Momap:DataEngine:Enabled=false`, network fetch false, source records disabled, and no outbound fixture calls outside tests.
- Require reviewed source metadata, a request budget, HTTPS, and an exact host allowlist before network access. Revalidate each redirect and DNS result; never allow user-provided queue URLs.
- Stage only; publication remains outside the worker. Duplicate pending records are rejected atomically; quarantined records remain available for review.
- Revert the Phase 04 checkpoint commit to roll back the code. The migration is additive. Do not remove its indexes/column from any database with ingestion runs; use a reviewed forward migration. The only modified database was an isolated, loopback-only test instance.
