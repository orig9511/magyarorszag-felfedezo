# Phase 01 decisions

1. **Keep the accepted Phase 00 baseline.** The phase starts from integrated `main` commit `bd8c9f9c4af1a1f704534ab2ce1054654aab06b6`.
2. **Use a modular .NET 10 solution.** API, Domain, Application, Infrastructure and DataEngine are separate projects in one solution; no microservice split is introduced.
3. **Keep the DataEngine inert.** No source adapter is registered and outbound network fetching remains disabled.
4. **Do not implement authentication or schema migration in the foundation.** The application actor is an interface only; no weak static credential is added.
5. **Preserve the Angular product UI while modernizing dependencies.** The official Angular update path reached 22.3.4, MapLibre is 5.24.2, and the Lucide integration was migrated to `@lucide/angular`. Type-only GeoJSON imports and the Angular 22 test-loader stubs keep the existing behavior; production build and 38 frontend logic tests pass.
6. **Use only local PostGIS configuration.** No Supabase credentials were supplied. No remote database writes or migrations were attempted.
7. **Mark Phase 01 PASS after final CI.** The standalone frontend audit is clean, local desktop/mobile fixture smoke passed, and Actions run `50800556172` succeeded on the current code head with both jobs green. OpenFreeMap reachability/rendering is deferred to Phase 03 and is not claimed successful. Owner authorized normal merge-commit integration and conditional Phase 02 continuation.
8. **Persist Markdown and JSON reports.** PDF generation tools are unavailable in the environment.
9. **Separate the legacy backend from the active npm graph.** The 96-file NestJS source tree is removed from the active worktree only after verifying it at `bd8c9f9c4af1a1f704534ab2ce1054654aab06b6`; historical branches and Git history remain intact. The frontend owns its lockfile.
10. **Resolve frontend security findings through supported toolchain migration.** Angular CLI/build moved to 22.3.2 and Angular packages to 22.3.4; `@lucide/angular` replaced the incompatible icon package. No major override was used. The isolated frontend `npm audit --json` now reports zero vulnerabilities.
11. **Keep the acceptance gate closed until final CI evidence exists.** Local production build, logic tests, clean install, and fixture browser navigation pass; external map-style resolution and GitHub Actions on the final commit are not verified. Do not merge or start Phase 02 yet.
