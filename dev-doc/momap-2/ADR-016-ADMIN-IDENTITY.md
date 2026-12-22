# ADR-016: Admin identity and session architecture

- **Status:** Accepted; patched dependency review approved; activation pending the persistence and security gates
- **Date:** 2026-12-21
- **Scope:** Phase 06 API identity and separate Angular admin

## Context

The admin surface handles source authorization, ingestion operations, moderation, publication, partner management, and audit data. It requires real identity, organization-scoped authorization, mandatory MFA for privileged roles, revocable sessions, CSRF protection for cookie-authenticated writes, login abuse throttling, and security audit records. A static operator token, fake MFA, client-only role checks, and custom password/MFA cryptography are unacceptable.

The existing `users` and `memberships` schema is the application identity and authorization source of truth. No external OIDC provider or its credentials are configured. The security workflow requires a dependency advisory scan before adding packages; the `gh-advisory-database` tool is unavailable in this environment.

## Decision

Use ASP.NET Core Identity with its EF Core store, persisting application users in the Momap database and mapping authorized accounts to the existing membership/organization model. Additive migrations must preserve existing user references. Use the supported Identity authenticator-app TOTP and recovery-code facilities; privileged roles require confirmed MFA at sign-in and on every authorization decision. Use secure, HTTP-only, same-site cookies with antiforgery validation for state-changing requests, server-side session tracking/revocation, login throttling, and audit records. Authorization must check both role and organization scope server-side on each request.

The separate Angular admin calls the same API auth surface and never stores bearer credentials in browser storage. User provisioning must not rely on an unauthenticated or static bootstrap token; initial operator setup needs a separately documented, one-time, non-production provisioning procedure.

## Consequences

- GitHub advisory [GHSA-47j5-f64q-w7xc](https://github.com/advisories/GHSA-47j5-f64q-w7xc) covers the original pin `10.0.15`. Review patched `10.0.16` using GitHub’s Advisory API and NuGet transitive auditing. The owner approved this alternate review mechanism for this version on 2026-12-22 because the named tool was unavailable.
- Check the exact package version and its resolved transitive dependencies before adoption. Keep the existing persistence and security tests as activation requirements.
- Authentication remains blocked until that scan is available and the persistence migration and security tests pass.
- No custom password hash, TOTP algorithm, or recovery-code implementation is permitted.
- The codebase must not expose admin routes or declare Phase 06 successful before anonymous denial, wrong-organization denial, MFA enforcement, session revocation, CSRF, rate-limit, and audited access tests pass.
- Phase 07 must configure and persist ASP.NET Data Protection keys securely; a process-local ephemeral key ring is not a deployable session configuration.

## Alternatives considered

- **External OIDC:** deferred because no provider is selected/configured and it would create an external account dependency. Revisit only with a documented provider and security review.
- **Handwritten cookie/password/TOTP implementation:** rejected because it duplicates security-sensitive framework behavior and violates the no-fake-MFA requirement.
- **Static bearer/master token:** rejected by the repository security contract.
