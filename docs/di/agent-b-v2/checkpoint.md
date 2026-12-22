# Agent B v2 checkpoint

## Baseline and isolation

- Baseline: `aaffbfcaf83a7ec4b9049957d4eb51f8623ce353`
- Implementation commit: `ca37f43ab8a8eec1cfd032afb3826b829e942db8`
- Deployment implementation commit: `df71ae5105cb139de4053447971bdee598811a66`
- Parent: reconciled candidate descended from `61cf5b70ed4db96534fd774782f0b27097b7d55c`
- Branch: `feature/di-platform-operations-v2`
- Integration branch observed latest: `5f614163aae5961dfac7a8295fafc65f9dfd93b0`
- Reconciliation PR: #25
- Previous draft PR: #24
- Draft PR: #26
- Agent A PR: #23
- PR publication: pending implementation commit

## Independent baseline review

- Public Angular and standalone admin are separate projects.
- The standalone admin fixture route remains isolated and protected routes use `/api/admin`.
- Recovered authentication sources were inventoried under `docs/di/reconciliation/recovered-identity/`.
- Recovered authentication was not present in the active dependency graph before this work.
- Identity EF Core 10.0.16 and EF Design 10.0.16 are now active package references.
- Six existing migrations remain present; one additive Identity/session migration was generated.
- Snapshot rollback fix and public snapshot behavior were preserved.
- CI already includes public/admin Angular, .NET, advisory and browser coverage.
- CI trigger now includes `integration/momap-2-reconciled`; EF migration model/update checks are present.
- Privileged API routes remain isolated behind MFA and server-side authorization.

## Implemented

- Framework-backed ASP.NET Core Identity for existing `MomapUser` IDs.
- Identity roles and role membership tables.
- Secure application and two-factor cookies.
- Antiforgery CSRF validation.
- Server-side 8-hour admin sessions.
- Session list/revoke endpoints.
- Password login and authenticator-app TOTP verification.
- MFA setup and MFA enable endpoints.
- Per-session MFA assurance claim.
- Recovery codes generated during MFA enablement and shown once in the standalone admin.
- Login lockout and fixed-window throttling.
- Organization owner/admin membership policy.
- System admin role policy.
- One-time interactive administrator provisioning command.
- Persistent Data Protection key path configuration.
- Runtime API base configuration for both Angular applications.
- CORS, trusted forwarded-header, secure cookie and HTTPS/HSTS configuration.
- Readiness now checks database connectivity.
- Protected source list/detail/policy/approve/reject/enable endpoints.
- Protected run history endpoint.
- Standalone admin already consumes source/run/session APIs.
- Additive migration backfills legacy normalized email/user name values and creates admin session/Identity tables.

## Validation

| Check | Result |
|---|---|
| Pinned SDK 10.0.405 install | PASS |
| Locked .NET restore/build | PASS, zero warnings/errors |
| .NET formatting | PASS |
| EF model drift | PASS, no pending model changes |
| .NET unit tests | PASS, 54/54 |
| .NET integration tests | PASS, 38/38 with explicit disposable PostGIS database |
| .NET contract tests | PASS, 8/8 |
| Public Angular tests/build/audit | PASS, 38 tests, zero npm advisories |
| Standalone admin browser/build/audit | PASS, 1 browser smoke, zero npm advisories |
| .NET package advisory scan | PASS, no vulnerable packages |
| PostGIS container | PASS, PostGIS 3.4.3 on loopback |
| Recovery replay test | PASS |
| Docker API/migration/worker/public/admin builds | PASS |
| API live/ready host smoke | PASS |
| Public/admin browser deep-link smoke | PASS |
| Docker Compose v2 full stack | BLOCKED, plugin unavailable |

## Regressions and blockers

- Gate 1 is meaningful but not complete until final peer review and hosted CI evidence.
- Durable AI batch jobs, moderation/snapshot HTTP write surfaces, partner/community submissions and national map tasks remain unfinished.
- The live public map tile experience remains subject to network and tile terms.
- Docker full-stack smoke and migration upgrade rehearsal beyond integration tests remain unfinished.
- Agent A cross-review is pending.

## Shared schema proposal

The additive Identity migration `20261222205920_RestoreIdentityAndAdminSessions` proposes:
- Identity columns on existing `users`
- ASP.NET Identity role/user/claim/login/token tables
- `admin_sessions`

This must be reconciled by the integration lead before merge. No Agent A DataEngine or shared job/migration code was modified.
