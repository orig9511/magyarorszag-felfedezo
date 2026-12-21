# Phase 06 — Known issues and blockers

**Status: BLOCKED; no Phase 06 runtime implementation exists.**

- **PHASE06-AUTH-PACKAGE-GATE:** `Microsoft.AspNetCore.Identity.EntityFrameworkCore` `10.0.15` has not been added because the mandated `gh-advisory-database` pre-addition scan tool is unavailable. Do not substitute custom password/MFA crypto or add the dependency without the required scan.
- **PHASE06-ADMIN:** no admin frontend, login/session endpoints, MFA enrollment, role matrix, organization scope enforcement, CSRF protection, or user provisioning flow exists.
- **PHASE06-CI:** Actions runs 50848819038 (Phase 05 checkpoint) and 50849178691 (latest branch commit) ended action-required before jobs; owner approval is required.

There are no new runtime defects from this documentation-only Phase 06 checkpoint.
