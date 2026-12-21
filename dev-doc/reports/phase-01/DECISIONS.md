# Phase 01 decisions

1. **Keep the accepted Phase 00 baseline.** The phase starts from integrated `main` commit `bd8c9f9c4af1a1f704534ab2ce1054654aab06b6`.
2. **Use a modular .NET 10 solution.** API, Domain, Application, Infrastructure and DataEngine are separate projects in one solution; no microservice split is introduced.
3. **Keep the DataEngine inert.** No source adapter is registered and outbound network fetching remains disabled.
4. **Do not implement authentication or schema migration in the foundation.** The application actor is an interface only; no weak static credential is added.
5. **Preserve Angular unchanged.** Existing frontend build and 38 logic tests pass. No dependency upgrade is attempted while the audit findings need security and compatibility review.
6. **Use only local PostGIS configuration.** No Supabase credentials were supplied. No remote database writes or migrations were attempted.
7. **Stop before merge and Phase 02.** The frontend audit has critical/high findings and the Compose runtime is unavailable; the manifest and phase report therefore remain BLOCKED.
8. **Persist Markdown and JSON reports.** PDF generation tools are unavailable in the environment.
