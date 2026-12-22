# MOMAP reconciliation report

The isolated candidate is `integration/momap-2-reconciled`, based on recovered integration commit `5f614163aae5961dfac7a8295fafc65f9dfd93b0`. The functional verification commits and exit codes are in [TEST-RESULTS.md](TEST-RESULTS.md).

| Input | Exact SHA |
| --- | --- |
| Previous common baseline | `61cf5b70ed4db96534fd774782f0b27097b7d55c` |
| Recovered integration | `5f614163aae5961dfac7a8295fafc65f9dfd93b0` |
| Agent A, draft #23 | `3344dcf6c61976587686fa54293f61235b2f380d` |
| Agent B, draft #24 | `50ca62b84c76f439a6f63528efd1e63a7b39f724` |
| Rescue | `c846f38dad86bd779fddf27aeaafe974592fcb75` |
| Historical recovery A | `4264c712cc0097497d27ebcff137305d8cac9434` |
| Historical recovery B | `736551b68830b1d1f79629c0dc7f821af232fa24` |

Controlled merges preserve Agent A and Agent B commit provenance in the candidate. `e41a73c` reconciles the DataEngine entry point and dependency graph. `76eced4` relocates the fixture cockpit into `apps/admin` and restores the public frontend routing from the recovered integration base. `f3be7ce` isolates the incomplete Identity source and adds CI coverage. `b26c107` adds a standalone admin browser assertion and corrects snapshot write ordering after the real lifecycle reproduced PostgreSQL unique-index failure in rollback. The current snapshot is retired before publishing the replacement, within the same transaction and advisory lock. The integration base and both agent branches were used as inputs.

| Stage | Outcome |
| --- | --- |
| R-00 | Input ancestry and file inventory verified. Gitleaks ran with full redaction and returned no findings on the scanned deltas. Two accidental command-output files were removed from the candidate. |
| R-01 | DataEngine and recovered import reconciled. The worker, municipal acquisition, offline batch and import paths are reachable. `provision-admin` recognizes the command and exits 78 while Identity is gated. |
| R-02 | The recovered standalone admin hosts the read-only fixture cockpit at `/fixtures`. Operational controls continue to require protected API contracts. The public frontend carries no Agent B admin cockpit. |
| R-03 | BLOCKED for activation. The recovered commit omitted the EF Identity store, session model, service wiring, and protected source and session endpoints. The preserved sources and recovered auth tests are under `recovered-identity/`. The owner approved GitHub Advisory API plus NuGet transitive review for patched 10.0.16. That isolated package review passed. The pinned 10.0.15 is affected by [GHSA-47j5-f64q-w7xc](https://github.com/advisories/GHSA-47j5-f64q-w7xc). The production application dependency graph still has no Identity EF provider. |
| R-04 | Six migrations retained. Clean database creation, upgrade from the previous schema and no model drift verified. Identity and future operations migration sequencing is documented separately. |
| R-05 | The rescue archive matches the primary publisher download byte for byte. The real import produced 20 distinct county-level units, including Budapest, in disposable PostGIS. |
| R-06 | Owner-reviewable routes, DTOs, permissions, storage and migration ownership are in [CONTRACTS.md](CONTRACTS.md). |
| R-07 | Integration-target PR and manual workflow configuration, public and admin builds/audits, and admin Chromium tests added to CI. Deployment and hosted CI status are tracked separately. |
| R-08 | See the exact verification matrix. The synthetic lifecycle found a snapshot rollback issue and drove the transactional fix. Privileged HTTP authentication and mutations stay gated. |
| R-09 | Candidate and next-agent instructions are recorded here. A draft review is the handoff boundary. |

Neither the rescue ZIP nor any database contents are bundled in the candidate. R-05 uses the official download pinned by SHA-256, with the inspected rescue copy as a reproducible offline source. No paid provider was used and no deployment was performed.
