# File reconciliation and ownership

The integration lead owns migration sequencing and shared contracts through candidate review. After the owner adopts the candidate, Agent A owns DataEngine acquisition, quality and offline intelligence. Agent B owns API, admin/public Angular and runtime integration.

| File or path | Classification and decision | Owner |
| --- | --- | --- |
| `services/Momap.DataEngine/Program.cs` | Overlap. Offline dispatch runs before the worker. Geographic import has its own command arguments and scoped importer. Provisioning exits explicitly while gated. | Agent A |
| `services/Momap.DataEngine/{Ingestion,Intelligence,Publication}` | Complementary. Retain Agent A extraction, budgets, batch validation and quality. Fix publication order in the existing snapshot publisher. | Agent A |
| `services/Momap.DataEngine/GeospatialImport`, `services/Momap.Infrastructure/GeospatialImport`, recovered geographic entities | Independent. Retain recovered import and hash/license provenance. | Agent A for import, integration lead for schema |
| `services/Momap.Infrastructure/Persistence/Migrations` and model snapshot | Schema-sensitive. Retain all six migration IDs and existing file history. | Integration lead |
| `apps/admin/src/app/admin.routes.ts`, `data-operations.component.ts` | Complementary. Place Agent B's fixture cockpit at `/fixtures` in the recovered standalone app. Real source and run views stay behind their session guard. | Agent B |
| `apps/frontend/src/app/app.routes.ts`, public access component | Duplicate admin entry point. Keep the recovered public paths and leave the fixture component solely in standalone admin. | Agent B |
| `services/Momap.Api/Program.cs`, `Endpoints/PublicApiEndpoints.cs` | Security-sensitive. Preserve the active public read contracts. The missing Identity registration is a release blocker. | Agent B |
| `docs/di/reconciliation/recovered-identity/{api,engine,tests}` | Security-sensitive incomplete recovery. Original endpoint, authorization, cookie, provisioning and test sources preserved verbatim outside application compilation. They require a data model, routes, reviewed dependencies and a test host before restoration. | Agent B with integration lead |
| `services/*/packages.lock.json`, `tests/*/packages.lock.json`, admin npm lockfile | Dependency overlap. Regenerate locked .NET closure for installer and parser dependencies. Pin Playwright for standalone admin checks. | Respective project owner |
| `.github/workflows/phase-01.yml`, `docker/nginx/frontend.conf` | Complementary. Add admin and integration validation and keep the public proxy from serving admin paths. | Agent B |
| Two root names beginning `= @(` and `er.email=` | Accidental command output and recovery file inventory. No credential-like pattern found in the read-only content inspection or redacted history scan. Paths removed after recording their origins. | Integration lead |
| Rescue `.gitignore` | Overbroad. Ignoring every `appsettings.json` would hide non-secret templates and was not integrated. | Integration lead |
| Rescue `Momap-Resources/datasets/AdministrativeUnits2025.gpkg.zip` | Binary dataset. Verified and imported from a scratch path. Use the publisher URL and digest for future distribution. | Agent A |
| Existing `docs/di/agent-a` and `docs/di/agent-b` checkpoints | Independent evidence. Preserve both at their historical SHAs. | Respective agent |

The machine-readable path inventory records each input delta relative to its common ancestor. It includes the binary path and the historical recovery inputs without reproducing the accidental file that embeds a contact address. See [input-paths.tsv](input-paths.tsv).
