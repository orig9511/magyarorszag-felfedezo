# Phase 02 — Known issues

**Status:** Phase 02 PARTIAL; these external/data-source gates remain unresolved.

- **DB-001 — Authorized official boundary archive unreachable.** The owner authorized `AdministrativeUnits2025.gpkg.zip`, supplied expected SHA-256 `ebac9e448f61a127ee99d8b6537c470756f15694cf938f39778f88ce5324348a`, and specified CC BY 4.0. Two direct downloads fail DNS resolution; a pinned public DNS-over-HTTPS request times out, so the file is not downloaded or hash-verified and no importer/test evidence exists. The 20 fixture polygons are synthetic only; do not publish them or describe them as the Hungarian 19 counties plus Budapest.
- **DB-004 — GeoPackage importer and import provenance absent.** No archive was available to validate safe extraction, layer/schema, `namespace = 'HU.AU.CY'`, EPSG transformation, geometry validation, transaction rollback, source metadata, or insert/update/no-op semantics. No GeoPackage/CRS runtime is installed, and the required dependency advisory tool is unavailable. The current EF model also has no county `updated_at` property or dedicated administrative import history table.
- **DB-002 — Remote Supabase unavailable.** No development connection secret was supplied; remote migration testing remains BLOCKED. Fresh local PostGIS migration and integration tests passed.
- **OPS-001 — Local Compose plugin unavailable.** The temporary direct PostGIS container verified migration behavior, but does not verify the repository Compose service in this environment.
- **TEST-001 — Test SDK emits an environment note.** `dotnet test` reports that `VSTEST_ARTIFACTS_DIRECTORY` is unset and falls back to a user-private temporary directory; test results are still successful.
