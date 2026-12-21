# Phase 06 — Known issues and blockers

**Status: BLOCKED; no Phase 06 runtime implementation exists.**

- **PHASE06-AUTH-PACKAGE-GATE:** `Microsoft.AspNetCore.Identity.EntityFrameworkCore` `10.0.15` has not been added because the mandated `gh-advisory-database` pre-addition scan tool is unavailable. Do not substitute custom password/MFA crypto or add the dependency without the required scan.
- **PHASE06-ADMIN:** no admin frontend, login/session endpoints, MFA enrollment, role matrix, organization scope enforcement, CSRF protection, or user provisioning flow exists.
- **PHASE06-CI:** Phase 05 push did not create an Actions run; the earlier Phase 04 run remains action-required.

There are no new runtime defects from this documentation-only Phase 06 checkpoint.
