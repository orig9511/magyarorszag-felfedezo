# Agent B execution checkpoint

## DI-00 — inventory and baseline

- **Status:** PASS for the static inventory; contract and migration ownership remain BLOCKED pending owner confirmation.
- **Branch:** `feature/di-platform-operations`
- **Baseline / current HEAD:** `61cf5b70ed4db96534fd774782f0b27097b7d55c`
- **Implementation checkpoint commit:** `39ff4b3d878d78bb0d5540e624ed2f46a3b28ceb`
- **Draft PR:** #24 against `integration/momap-2-phase-02-07`; PR head at creation `ad92820e645724916169856b49472db6ff3da8e8`.
- **Remote:** `origin` = `https://github.com/orig9511/magyarorszag-felfedezo`; `integration/momap-2-phase-02-07` remote HEAD verified at the same SHA. Remote `main` observed at `bd8c9f9c4af1a1f704534ab2ce1054654aab06b6`.
- **Initial worktree:** clean. No integration-branch or peer-branch writes.
- **Agent A:** open draft PR head `a209d4e55a50a7bad8c24c77307c836d85514224`; changes listed by GitHub are `To-do.md`, `docs/di/agent-a/checkpoint.md`, `services/Momap.DataEngine/Ingestion/SafeSourcePayloadFetcher.cs`, and `tests/Momap.UnitTests/DataEngineTests.cs`. The GitHub checkpoint has been read. No shared API contract or migration writer is designated there.
- **Coordination:** proposed Agent A as sole writer for shared source/job/quality/moderation schema and engine-facing contracts, with Agent B consuming owner-approved contracts. Requested owner confirmation and the contract/migration owner in PR #23 comment `https://github.com/orig9511/magyarorszag-felfedezo/pull/23#issuecomment-7964614285`. No shared contract or migration has been changed.

### Verified architecture inventory

| Area | Evidence and status |
|---|---|
| API | ASP.NET Core 10 modular solution (`Momap.sln`); API routes are in `services/Momap.Api/Endpoints/PublicApiEndpoints.cs`. Implemented endpoints are public GETs for geography, POIs, events, and published guides, plus health. Admin/source/job/moderation/partner write APIs are not implemented. |
| Public/admin frontend | One standalone Angular application under `apps/frontend`; public routes include landing, explore, and guest guides. Admin/partner screens are in `features/access`; no separate admin application exists. |
| Auth/RBAC | API has no configured authentication or authorization middleware. `AccessComponent` calls `/api/access/*` and `/api/partner/*`, which are absent from the active API. The frontend role check is not server-side authorization. `dev-doc/momap-2/ADR-016-ADMIN-IDENTITY.md` accepts ASP.NET Core Identity but blocks implementation pending its dependency advisory gate and security tests. |
| Database/migrations | EF Core/PostGIS model is in `MomapDbContext`; five migration pairs plus model snapshot are present under `services/Momap.Infrastructure/Persistence/Migrations`. No migration was created or applied. |
| Docker | Root `compose.yaml` defines only a loopback-bound PostGIS 17/3.4 service pinned by digest. `apps/frontend/Dockerfile.dev` is the only application Dockerfile found; no production API/container setup was found. |
| CI | `.github/workflows/phase-01.yml` contains .NET restore/advisory/build/format/test, frontend install/audit/build/test, and PostGIS Compose smoke jobs. Pull requests currently target `main`; the integration branch is a push trigger. No workflow was changed. |
| Contracts | `dev-doc/momap-2/API_CONTRACTS.md` documents the current public v1/legacy surface and proposed admin/auth/partner endpoints. Those proposed endpoints are not implemented contracts. `DATABASE_SCHEMA.md` is a logical design, not proof of an applied schema. |

## DI-01 — platform stabilization

- **Status:** PARTIAL; Angular baseline verified. .NET verification and real auth are BLOCKED.
- Restored the existing locked frontend dependencies only; no manifest or lockfile changed.
- Existing access/admin calls depend on absent backend endpoints. Auth was not fabricated and no dependency was added because ADR-016 requires an unavailable advisory gate.
- Exact SDK is unavailable: `global.json` requires .NET SDK `10.0.405`; only SDK `11.0.101` is installed. `dotnet build Momap.sln --no-restore -warnaserror` exited 155 before compilation. .NET tests: NOT_RUN.

## DI-02–04 — fixture-only operations UI

- **Status:** PARTIAL; visual prototype only, not an operational or authorized admin surface.
- Added `apps/frontend/src/app/features/access/data-operations.component.ts`, embedded in the admin view and available at `/admin/demo`.
- The fixture-only screens show source candidates/status/method/schedule/run failures and separate access/extraction/storage/republishing rights; AI job examples, disabled provider settings, and EUR 0 cap; moderation evidence comparison, duplicate/lifecycle examples, and snapshot status.
- No source fetch, provider call, import/export, moderation decision, approval, retry, or publication can be triggered. Mutating controls are disabled. The demo is visibly labeled as fixture-only.
- Real API integration and server-side RBAC remain BLOCKED on the owner-approved contract/migration handoff and ADR-016 identity gate. No API or DB code was changed.

## Validation and exact results

| Command | Result |
|---|---|
| `git status --short --branch` before changes | PASS, clean `integration/momap-2-phase-02-07` |
| `git ls-remote origin refs/heads/integration/momap-2-phase-02-07 refs/heads/main` | PASS, integration `61cf5b7`, main `bd8c9f9` |
| `cd apps/frontend && npm ci` | PASS, 328 packages installed; npm reported 0 vulnerabilities |
| `npm test` (root convenience script) | PASS, 38/38 frontend tests |
| `cd apps/frontend && npm audit --audit-level=high` | PASS, 0 vulnerabilities |
| `cd apps/frontend && npm run build` | PASS, production Angular build; three existing CommonJS optimization warnings (`maplibre-gl`, `qrcode`, `polygon-clipping`) |
| `cd apps/frontend && npm run dev -- --host 127.0.0.1` + `curl -fsSI --max-time 20 http://127.0.0.1:4200/admin/demo` | PASS, local route returned HTTP 200 |
| Playwright `/admin/demo` smoke | PASS, source/AI/moderation tabs rendered; AI cap was €0, provider and mutation controls disabled; resource inspection found no `/api/` or non-local HTTP requests |
| `git diff --check` | PASS |
| `dotnet build Momap.sln --no-restore -warnaserror` | BLOCKED, exit 155; required .NET 10.0.405 not installed; SDK 11.0.101 only |
| .NET tests / Docker Compose / runtime API auth | NOT_RUN; SDK unavailable, no auth endpoints, Docker not used |
| `gh pr checks 24` | NOT_RUN/BLOCKED, no checks reported for the feature branch; workflow PR trigger targets `main`, not integration |
| `git push -u origin feature/di-platform-operations` | PASS; isolated branch published; integration ref unchanged |

## Gates, blockers, and next exact actions

- **Gate 1 peer review:** BLOCKED. Agent A has a PR head SHA, but no ready-for-review notice was identified; .NET 10 is also unavailable for black-box integration tests. No peer code was changed.
- **PR CI:** BLOCKED/NOT_RUN. PR #24 is draft and targets the integration branch; `gh pr checks 24` reported no checks, consistent with the workflow PR trigger filtering only `main`. No workflow trigger was changed in this phase.
- **Dependency/security validation tools:** `gh-advisory-database`, path-based `secret_scanning`, and coordinated `parallel_validation` were not available in the loaded tool set. No new dependency was introduced. Local diff review and `git diff --check` are not substitutes for those gates.
- **Next:** obtain owner confirmation for the shared contract/migration writer and the dependency advisory/security gate; install/use the pinned .NET 10.0.405 SDK in an authorized environment; then implement DI-01 auth/API stabilization and connect fixture screens only to the approved API contracts. Keep DI-05–08 NOT_RUN until their prerequisites are available.
- **Rollback:** no database, Docker volume, production service, or external provider was touched. Revert the three frontend code files if the UI prototype is rejected; revert the documentation checkpoint independently if needed.
- **Secret scan:** no path-based secret-scanning tool was available. A local scan of all six changed paths found no common credential/private-key patterns; the full staged diff was manually reviewed.
- **Pull request template:** no `.github/PULL_REQUEST_TEMPLATE.md` or `.github/PULL_REQUEST_TEMPLATE/` files were found.
