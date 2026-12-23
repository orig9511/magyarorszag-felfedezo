# Agent B v2 handoff

## Branch and PR

- Branch: `feature/di-platform-operations-v2`
- Deployment implementation commit: `df71ae5105cb139de4053447971bdee598811a66`
- Baseline: `aaffbfcaf83a7ec4b9049957d4eb51f8623ce353`
- Previous Agent B PR: #24
- Reconciliation PR: #25
- Draft PR: #26
- Agent A PR: #23

## Reusable components

- `AdminAuthEndpoints` for cookie, antiforgery, TOTP, MFA setup, logout and sessions.
- MFA enablement generates one-time recovery codes; the standalone login UI displays them once.
- `AdminCookieEvents` for server-side session lifetime and revocation.
- `MomapMfaHandler` and `OrganizationAdminHandler` for privileged authorization.
- `FirstAdminProvisioner` and `FirstAdminProvisionCommand` for one-time first-admin provisioning.
- `AdminOperationsEndpoints` for source and run history.
- Standalone admin source/run/dashboard/login components with real API service methods.
- Identity EF migration and model snapshot.

## API assumptions

- Admin routes use `/api/admin` with secure, HTTP-only, strict same-site cookies.
- Writes require `X-Momap-CSRF`.
- Every privileged route requires the `system_admin` role and MFA assurance.
- Organization routes require an active owner/admin membership.
- Source policy changes reset approval and disable activation.
- Source enablement requires approved status.
- Provider credentials and paid API calls remain out of scope.

## Known blockers

- Shared migration and contract adoption are integration-lead-owned.
- Recovery code UX/test work remains.
- Moderation/snapshot HTTP surfaces, partner/community workflows and AI durable jobs require coordinated Agent A contracts.
- Hosted CI and Agent A peer review are pending.
- No deployment or live acquisition was performed.

## Next exact actions

1. Integration lead reviews/reconciles the Identity migration and model proposal.
2. Restore and test recovery codes.
3. Connect moderation and snapshot HTTP endpoints to existing DataEngine services.
4. Add partner/community submission endpoints with tenant scope.
5. Complete public discovery detail/sidebar and mobile acceptance.
6. Add full-stack Docker/Nginx/CI smoke and pilot checklist.
