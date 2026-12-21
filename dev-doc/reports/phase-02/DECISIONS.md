# Phase 02 decisions

1. Use only an isolated local PostGIS database because no secure Supabase development credential is available.
2. Never create or publish synthetic boundary data as though it were an official county dataset. Track official 20-unit geometry import as blocked until primary-source license, attribution, and download rights are verified.
3. Keep schema migrations forward-only for data-bearing databases; migration `Down` methods fail closed.
4. Require `approval_status = 'approved'` before a data source may be enabled; enforce this at the database layer as well as future application policy.
5. Continue sequentially on the single integration branch under ADR-015. A blocked Phase 01 PR is not treated as merged into `main`.
