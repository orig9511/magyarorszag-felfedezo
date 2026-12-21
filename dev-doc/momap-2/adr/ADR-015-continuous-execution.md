# ADR-015: Continuous Phase 02–07 execution on one isolated integration branch

- **Status:** Accepted by explicit owner instruction
- **Date:** 2026-12-21
- **Scope:** This MOMAP 2.0 Phase 02–07 execution only

## Context

Phase 01's application code passed GitHub Actions run `50800556172` at commit `b6a98abc2f23693e5498f1e1b30507192029cad6`. PR #22 remains open and draft; the latest known PR head is `3a689566d1e7b92fa63f00ce843cee6610403b57`, and its latest Actions run was stopped as `action_required` before any jobs. The documented GitHub API approval attempt was rejected with HTTP 403. The owner explicitly authorized continuing isolated implementation under a single integration branch instead of waiting for a main merge.

## Decision

Use `integration/momap-2-phase-02-07`, created from the latest Phase 01 report head `3a689566d1e7b92fa63f00ce843cee6610403b57`, whose application code is the same code validated by run `50800556172`. Implement Phases 02 through 07 sequentially on this branch, with separate phase commit groups, exact SHA checkpoints, and phase reports. Maintain the central `dev-doc/reports/EXECUTION-STATE.json`.

## Constraints

- Do not merge PR #22 or modify `main` while required GitHub checks/approvals are blocked.
- Do not call an approval-gated workflow approved, bypass branch protection, force-push, or delete historical branches.
- Phase 01's code verdict remains PASS, but its PR integration status remains BLOCKED; the integration branch is not equivalent to `main`.
- Continue to enforce the original architecture, data protection, security, testing, licensing, and deployment restrictions.
- Prepare at most one final integration PR after the required gates are satisfied; stop for owner review after Phase 07.

## Consequences

This branch contains Phase 01 plus the ordered Phase 02–07 changes until a reviewed integration is authorized. Any Phase 02–07 failure remains visible in its report and blocks claiming that phase PASS; external service access can be recorded BLOCKED while independent local work continues.

## Rollback

Before integration, revert only the relevant phase commit group on the integration branch. Database migrations must use the documented non-destructive forward-fix policy; do not roll back or drop data-bearing objects automatically.
