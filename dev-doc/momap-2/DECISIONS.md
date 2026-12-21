# Architecture decision register (ADR)
| ID | Choice | Status | Why / caveat |
|---|---|---|---|
| ADR-001 | ASP.NET Core 10 LTS modular monolith | ACCEPTED | stability/career goal/portability; no microservices in first version |
| ADR-002 | PostgreSQL + PostGIS; Supabase DEV only | ACCEPTED | managed pilot DB, portable EF migrations; real remote connection still not verified |
| ADR-003 | Cloudflare Pages frontend/admin, R2 optional; API VPS preferred | CONDITIONAL | compare cost/performance Phase07, no purchase |
| ADR-004 | MapLibre + existing Angular frontend | ACCEPTED | preserve verified build; modernize incrementally |
| ADR-005 | Clean backend rebuild, legacy NestJS reference only | ACCEPTED | BUG-008/009 superseded, don't patch |
| ADR-006 | Local PostGIS fixtures until authorized remote credentials | ACCEPTED | secrets and low-cost testing |
| ADR-007 | Source approval + disabled network scraping by default | ACCEPTED | licensing/privacy/cost risks |
| ADR-008 | One active phase branch, merge after full gates | ACCEPTED | avoid historical 24-branch sprawl |
| ADR-009 | Separate admin app with MFA/RBAC | ACCEPTED | protect operational surface |
| ADR-010 | Versioned snapshots + PostGIS dynamic viewport | ACCEPTED | reliable rendering with stable publication |
| ADR-011 | Identity implementation selection | OPEN (Phase01/06) | ASP.NET Identity vs OIDC, threat model |
| ADR-012 | Hosting VPS vs Cloudflare Containers, bandwidth fees | OPEN (Phase07) | measured TCO and service lifecycle |
| ADR-013 | Tile provider/licensing and degraded fallback | OPEN (Phase03) | avoid reliance on one free external style |
| ADR-014 | Angular version upgrade | OPEN | not part of arbitrary restructuring |
| ADR-015 | Continuous Phase 02–07 execution on one isolated integration branch | ACCEPTED (owner instruction, 2026-12-21) | PR #22 is `action_required`/UNSTABLE; proceed from verified Phase 01 code without bypassing GitHub approval, touching `main`, or claiming Phase 01 is merged |
| ADR-016 | Admin identity and session architecture | ACCEPTED (implementation blocked on dependency advisory gate) | ASP.NET Core Identity with EF Core persistence, TOTP MFA, scoped role+organization authorization, server-managed revocable sessions; no custom password/MFA cryptography or static operator token |
## Governance
The existing `AGENTS.md` is scoped to pre-Momap2 audit and says base `feature/initial-implementation`, disallows implementation without approval and asks separate approval for commit/push. Current owner instruction explicitly authorizes Momap2 **Phase01–07** implementation and phase branch workflow; agent must update AGENTS.md in Phase01 PR accordingly. Retain the strongest protection on secrets, destructive changes, external account writes, paid services and production deploy. If tooling policy still demands human approval for merge, do not bypass.
