# Phase 02 — Database foundation

**Status: PARTIAL.** The schema, migrations, isolated PostGIS verification, and test fixtures pass. The required import of licensed, official geometries for all 20 Hungarian administrative units remains blocked because no primary-source license and downloadable dataset were verified. Synthetic test areas are not represented as real county boundaries.

**Baseline:** `3a689566d1e7b92fa63f00ce843cee6610403b57` (contains the application code validated by Actions run `50800556172` at `b6a98abc2f23693e5498f1e1b30507192029cad6`).

**Checkpoint commit:** `b66f7022cc7a193d3f5c63b387aee4b474a1d94a`.

## Scope

Implemented the Phase 02 EF Core/PostgreSQL/PostGIS data model, explicit snake_case schema mapping, versioned migrations, deterministic fixtures, and real isolated-database tests. Supabase remains unused because no remote credentials were provided. The official boundary import is not claimed complete.

## Implementation and evidence

- Added 21 persistence tables for geography, catalog/provenance, events/occurrences, identity/organizations, ingestion/staging, moderation/audit, guides, ads, and publication snapshots.
- Added generated EF Core migrations `20261221145601_InitialDatabase` and `20261221145950_RequireApprovedSources`, with an EF-generated model snapshot. Startup does not auto-apply migrations. Down migrations reject destructive rollback; use forward corrections after review.
- Configured PostGIS geometry types at SRID 4326, GIST indexes for counties/POIs/event occurrences, deterministic query indexes, FKs, quality/time/budget checks, and source approval enforcement (`enabled` requires `approval_status = approved`).
- Added a design-time factory requiring `ConnectionStrings__Momap` and pinned `dotnet-ef` 10.0.15. The EF design package is private to the API toolchain.
- Added database tests that seed 20 **synthetic test areas**, synthetic Budapest and Debrecen settlement/POI fixtures with two event occurrences, and a disabled fixture source. Their illustrative coordinates and geometries are test data only; they do not satisfy the official county-boundary import requirement.
- Verified a fresh `template0` database had no PostGIS extension before migration. EF migrations installed PostGIS 3.4.3; the resulting database had 21 application tables, two applied migrations, and all three required spatial GIST indexes.
- Test run: 9 unit, 10 integration (including real migration/PostGIS), and 8 contract tests passed; 0 failed or skipped.

### Commands and results

| Command | Result |
|---|---|
| `DOTNET_ROOT=/tmp/dotnet10 /tmp/dotnet10/dotnet restore Momap.sln --locked-mode` | PASS, exit 0 |
| `DOTNET_ROOT=/tmp/dotnet10 /tmp/dotnet10/dotnet build Momap.sln --no-restore -warnaserror` | PASS, 0 warnings, 0 errors |
| `DOTNET_ROOT=/tmp/dotnet10 /tmp/dotnet10/dotnet format Momap.sln --verify-no-changes --no-restore` | PASS |
| `ConnectionStrings__Momap=<loopback test DB> dotnet tool run dotnet-ef migrations has-pending-model-changes --project services/Momap.Infrastructure --startup-project services/Momap.Api --context MomapDbContext` | PASS; no pending model changes |
| `MOMAP_TEST_DB=<loopback momap_test_* DB> dotnet test Momap.sln --no-build --no-restore` | PASS: 27 total (9 unit, 10 integration, 8 contract) |
| `dotnet list Momap.sln package --vulnerable --include-transitive` | PASS; no vulnerable packages reported |

The local pinned PostGIS image was bound to loopback only. The local Compose plugin is unavailable, so no Phase 02 Compose validation is claimed. The exact test password was ephemeral and is intentionally not recorded.

## Blockers / limitations

- **BLOCKED:** Official Lechner primary page `https://data.lechnerkozpont.hu/en/datasets/hungarian-administrative-boundary-database` could not be resolved from this environment; the available search excerpt did not establish the dataset license/download rights. A third-party license summary is not sufficient evidence. Do not import or publish the data until primary-source terms and attribution are verified.
- **BLOCKED:** Supabase connection is unavailable; only local PostGIS was used.
- **BLOCKED:** Local Docker Compose plugin is unavailable; direct isolated container testing is not a Compose smoke test.
- No production/remote database was accessed or changed.

## Rollback

The only database writes were to an isolated local test container, which is removed after verification. No shared or remote database requires rollback. Both migration `Down` methods fail closed; if a data-bearing database has applied these migrations, use a reviewed forward migration rather than dropping tables or constraints.
