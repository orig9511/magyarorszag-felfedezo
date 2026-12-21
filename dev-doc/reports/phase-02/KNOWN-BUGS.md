# Phase 02 — Known issues

**Status:** Phase 02 PARTIAL; these external/data-source gates remain unresolved.

- **DB-001 — Official boundary data/license unverified.** Lechner's official metadata host did not resolve from the environment, and search results did not establish a primary-source license/download authorization. The 20 fixture polygons are synthetic only. Do not publish them or describe them as the Hungarian 19 counties plus Budapest.
- **DB-002 — Remote Supabase unavailable.** No development connection secret was supplied; remote migration testing remains BLOCKED. Fresh local PostGIS migration and integration tests passed.
- **OPS-001 — Local Compose plugin unavailable.** The temporary direct PostGIS container verified migration behavior, but does not verify the repository Compose service in this environment.
- **TEST-001 — Test SDK emits an environment note.** `dotnet test` reports that `VSTEST_ARTIFACTS_DIRECTORY` is unset and falls back to a user-private temporary directory; test results are still successful.
