# Phase 03 — Known issues

**Status:** PARTIAL; listed items are not represented as passing acceptance criteria.

- **PHASE03-DATA — Official boundary data/license unverified.** Counties and geometry behavior was exercised with synthetic fixtures. Obtain and verify a primary-source license and import provenance before claiming all 20 real administrative units are available.
- **PHASE03-MAP — OpenFreeMap is unreachable here.** Browser request failed with `ERR_NAME_NOT_RESOLVED`; remote style and tile rendering remain unverified. Recheck from a supported CI/browser network and confirm provider attribution/terms.
- **PHASE03-CLIENT — Generated TypeScript client missing.** Existing DTOs were manually aligned with API contracts; generate and validate a client before treating the documented generation requirement as complete.
- **PHASE03-E2E — Full desktop/mobile acceptance matrix not run.** The recorded local browser smoke covered API proxy requests and the mobile cookie/list layout, not all filtering, marker/detail, no-content, API-unavailable, console, and network assertions. No screenshot or trace was retained.
- **PHASE03-CI — No Actions result for this final code.** The .NET test step now sets `MOMAP_TEST_DB` and `ConnectionStrings__Momap` to the same test database; verify the corrected job in GitHub Actions.
- **BUILD-001 — Existing Angular CommonJS warnings.** Production build passes, but warns for `maplibre-gl`, `qrcode`, and `polygon-clipping`; no dependency changes were made in Phase 03.
