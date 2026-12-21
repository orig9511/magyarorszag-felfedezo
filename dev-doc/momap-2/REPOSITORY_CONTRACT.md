# Repository structure és kódolási szabályok
## Célfa
```
apps/frontend/               # átvett Angular frontend; standalone npm project/lockfile
apps/admin/                  # külön Angular admin (Phase06)
services/Momap.Api/
services/Momap.Application/
services/Momap.Domain/
services/Momap.Infrastructure/
services/Momap.DataEngine/
services/Momap.Contracts/    # DTO/API típuskötések, ha szükséges
tests/Momap.UnitTests/
tests/Momap.IntegrationTests/
tests/Momap.ContractTests/
tests/e2e/
infrastructure/docker/
infrastructure/cloudflare/
infrastructure/database/
infrastructure/monitoring/
packages/api-client/         # generált, determinisztikus TypeScript kliens
packages/ui/                 # kizárólag indokolt közös UI
dev-doc/momap-2/
dev-doc/reports/phase-XX/
.github/workflows/
AGENTS.md
README.md
.env.example
compose.yaml
```
The former NestJS source tree is not active code or an npm workspace. Its exact, complete 96-file source reference is commit `bd8c9f9c4af1a1f704534ab2ce1054654aab06b6` in `main` history; inspect files with `git show <sha>:apps/backend/<path>` rather than restoring them. Keep `apps/frontend` at its existing path for Phase 01; any later `apps/web` rename must be separately justified and update all build/test/docs paths.
## Strukturális invariánsok
- Domain sem EF-t, sem HTTP-t, sem Npgsql-t nem importál; Application Domain-t; Infrastructure implementál; API csak kompozíció és HTTP transzport; Worker nem közvetlenül ír publikus táblát pipeline nélkül.
- Modulonként `Features/<Module>/{Contracts,Services,Validators}`, nem globális mindent tartalmazó `Utils` és nem duplikált repository.
- Async cancellation token end-to-end, nullable enabled, warnings as errors a saját kódon, explicit exception mapping RFC7807, structured logs correlationId.
- SQL migrations verziózottak; nincs auto-`EnsureCreated` production; startup nem végrehajt destruktív migrációt.
- CI ugyanazokat a parancsokat futtatja, mint a README; ne építs make-believe placeholder testet; a `npm test` ne legyen csupán build.
- Branch egyszerre max 1 aktív `phase/*`; docs branch csak tervírás idejére. Egyedi fájlnév, nincs rootban OUTPUT-*.md szaporítás. Történeti docs archiválhatók a megfelelő helyen a régi adat elvesztése nélkül.
- Közös UI csomag csak két valós használó után; `apps/frontend` to `apps/web` névváltásnál update scripts, angular.json, GitHub workflow, docs.
## Definition of done
A README-ből új klónon, csak `.env.example` alapján (secrets nélkül local fixture) fut `docker compose up`, migráció, fixture seed, API health, web smoke; new developer flow ellenőrzött, nem feltételezett.
