# Phase 02 decisions

1. Use only an isolated local PostGIS database because no secure Supabase development credential is available.
2. The owner authorizes only the specified Lechner AdministrativeUnits2025 GeoPackage (`https://inspire.lechnerkozpont.hu/inspire/atom/data/AdministrativeUnits2025.gpkg.zip`), with supplied expected SHA-256 `ebac9e448f61a127ee99d8b6537c470756f15694cf938f39778f88ce5324348a` and CC BY 4.0. This does not authorize other scraping. Keep the official import blocked until the exact archive is reachable, checksum-verified, and tested.
3. Use `admin_code` as the idempotent import key; preserve county IDs, no-op timestamps, and existing records. Never automatically delete counties absent from a subsequent source release.
4. Keep schema migrations forward-only for data-bearing databases; migration `Down` methods fail closed.
5. Require `approval_status = 'approved'` before a data source may be enabled; enforce this at the database layer as well as future application policy.
6. Continue sequentially on the single integration branch under ADR-015. A blocked Phase 01 PR is not treated as merged into `main`.
