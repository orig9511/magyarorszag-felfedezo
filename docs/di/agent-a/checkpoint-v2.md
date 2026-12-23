# Agent A v2 checkpoint

- Branch: `feature/di-data-intelligence-v2`.
- Verified development base: `aaffbfcaf83a7ec4b9049957d4eb51f8623ce353` from reconciliation PR #25.
- Verified code commit: `d08d619e007440d07e4ce459d787781296135d40`.
- Agent B's observed branch head: `50ca62b84c76f439a6f63528efd1e63a7b39f724`. Treat its fixture-only checkpoint and the held Identity work in #25 as earlier evidence.

| Stage | Implemented and checked | Still gated |
| --- | --- | --- |
| DI-01 | Optional restart-safe source/URI cache with ETag, Last-Modified and hashes. Request cap counts retries and redirects. Distinguishes body-read failures, honors Retry-After on server responses, and counts attempts on structured fetch failures. Existing municipal bounds stay active. | Shared validator persistence and authoritative monthly HTTP reservation require the source/jobs contract. |
| DI-02 | Passive alternate RSS/Atom/ICS and JSON-LD hint detection, immutable candidate observations, four separately pending rights, bounded PostGIS health report and two-city pilot allowlist. | Shared registry, qualification and privileged durable rights decisions require the approved contract and migration order. |
| DI-03 | Task verification before invoking a local provider; read-only accepted proposal review with provenance after task expiry. Existing verified imports, replay protection, and disabled paid adapter preserved. | Shared batch job status, moderation linkage and atomic paid budget ledger follow the registry/job migration. |
| DI-04 | Filters existing duplicate candidates by UTC time window and checks time and distance before edit distance. PostGIS duplicate and snapshot regressions pass. | End-to-end privileged moderation remains Platform/Identity work. |
| DI-05 | Read-only selector proposal checks with exact expected titles, publishable counts, bounded extraction and fixture fingerprints. | Profile activation requires a human decision; no automatic self-modification. |
| DI-06 | PostgreSQL advisory lock prevents overlapping compliant worker sessions for the same source. The lock is released on dedicated connection disposal. Both competing and unrelated source cases verified. | The lock is source exclusion, not durable leased work. Partitioned jobs, fencing, heartbeat, retry/dead-letter and resumable writes follow the shared migration. |
| DI-07 | Acquisition request/unchanged counters and scheduled-run outcome/latency metrics, with bounded tag cardinality. A 600-card fixture verifies bounded result extraction. | Production telemetry export, load profile and capacity rehearsal pending. |
| DI-08 | Two-city fixture profiles, restricted configuration template and five historical leads. [Pilot readiness](pilot-readiness.md). | BLOCKED for live work. No recorded current approvals or actual pilot runs. |
| Gates 1–3 | Agent A local regression verified. | Privileged authorization, shared job persistence, and reciprocal cross-review remain open. No release approval. |

## Verification

- PASS (exit 0): `dotnet restore Momap.sln --locked-mode`; `dotnet build Momap.sln --no-restore -warnaserror -m:1`; `git diff --check`.
- PASS (exit 0): `dotnet test Momap.sln --no-build --no-restore -m:1` on a fresh isolated loopback PostGIS database `momap_test_di_v2_review`. 62 unit, 37 integration and 8 contract tests. An earlier integration run found the connection-string copy lost the password after an open. The corrected connection clone preserves Npgsql credentials and TLS settings.
- PASS (exit 0): `dotnet tool run dotnet-ef migrations has-pending-model-changes --no-build --project services/Momap.Infrastructure --startup-project services/Momap.Api`. Identity remains first in the migration plan. No new EF migration or schema drift.
- PASS (exit 0): offline `discover-record` produced two observations then zero on replay. `selector-review` found one publishable fixture event. `batch-import` accepted one proposal then zero on replay; `batch-review` verified the saved title. Fixture and output evidence: `/workspace/scratch/momap-v2-review-AEACc4`.
- NOT_RUN: authorized live acquisition, new provider calls, production deployment. EUR 0 provider spend.

The next shared change is an owner-reviewed registry and job contract after the Identity migration. The existing migration sequence defines registry and acquisition before AI persistence. The current workflow targets `main` and `integration/momap-2-phase-02-07`; Agent B owns review of CI for drafts targeting `integration/momap-2-reconciled`.
