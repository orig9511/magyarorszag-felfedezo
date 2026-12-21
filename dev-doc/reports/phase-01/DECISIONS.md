# Phase 01 decisions

1. **Keep the accepted Phase 00 baseline.** The phase starts from integrated `main` commit `bd8c9f9c4af1a1f704534ab2ce1054654aab06b6`.
2. **Use a modular .NET 10 solution.** API, Domain, Application, Infrastructure and DataEngine are separate projects in one solution; no microservice split is introduced.
3. **Keep the DataEngine inert.** No source adapter is registered and outbound network fetching remains disabled.
4. **Do not implement authentication or schema migration in the foundation.** The application actor is an interface only; no weak static credential is added.
5. **Preserve the Angular product UI while modernizing dependencies.** The app was migrated through Angular 21.2.28 with official major-version tooling where available, MapLibre moved to 5.24.2, and the official application-builder migration was applied. A type-only adaptation aligns `querySourceFeatures` with MapLibre 5; production build and 38 frontend logic tests pass.
6. **Use only local PostGIS configuration.** No Supabase credentials were supplied. No remote database writes or migrations were attempted.
7. **Stop before merge and Phase 02.** Native frontend workspace audit reports one critical and three high build-tool findings; no high/critical risk is accepted. Compose runner smoke passed on run `50777590946` / head `fa2a747`; runner-based Playwright smoke remains unverified. Phase 01 remains BLOCKED.
8. **Persist Markdown and JSON reports.** PDF generation tools are unavailable in the environment.
9. **Do not alter the legacy NestJS dependency tree.** `cross-spawn`, `body-parser`, and `picomatch` resolve to lock nodes shared with legacy dependencies. Scoped override experiments changed shared nodes and were reverted. No package risk is accepted or suppressed.
10. **Stay on Angular 21 for this security pass.** The official release schedule lists Angular 21 as LTS through June 2027 and Angular 22 as active, but the installed `lucide-angular@1.0.0` only declares Angular 13–21 peer support. Upgrading to Angular 22 would require replacing or changing the icon integration; that compatibility change is not justified while preserving the UI and is not included in this targeted pass.
11. **Use npm's workspace advisory evaluation.** The custom graph helper omitted peer dependencies and applied monorepo package-name severity to each reachable version. Replace it with `npm audit --workspace=apps/frontend --audit-level=high`, which correctly reports the frontend `glob@13.0.7` advisories as moderate while retaining the actual critical/high findings.
