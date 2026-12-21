# AUDIT — Momap stabilizáció

**AUDIT STÁTUSZ: CLOSED_WITH_ACCEPTED_LEGACY_LIMITATIONS** (tulajdonosi döntés, 2026-12-21). A teljes legacy alkalmazás működési státusza: **PARTIAL**. A PR #19 az elfogadott legacy fejlesztési baseline; a NestJS backend nem kerül tovább javításra, az ASP.NET Core újraépítés a Momap 2.0 Master Plan jóváhagyása után indul. Az elfogadott korlátok: BUG-008, BUG-009 (LEGACY / SUPERSEDED_BY_REBUILD), BUG-004/005/006/010 (legacy). Az audit nem ismétlődik; a frontend leltár: FRONTEND-INVENTORY.md.

Dátum: 2026-12-21 | Forrás SHA (main): f2f1c8f6fbcfdb688e7829ca72fa5306e32cf791 | Vizsgált jelölt: 4db36647e5accaf66de38805b167b879bb582db5 (feature/momap-firecrawl-tiles-020) | Célbranch: nincs létrehozva (lásd CONSOLIDATION-REPORT.md)

## 1. Remote állapot (ellenőrizve, `git ls-remote`, `gh pr list`)
- Default branch: `main` = f2f1c8f (README + dev-doc, 4 commit). A korábbi „README-only main" állítás a dev-doc commitokig igaz volt.
- 24 remote ág (a korábbi audit állítása IGAZOLVA), 0 tag, 18 nyitott draft PR (#1–#18), mind MERGEABLE.
- A PR-ek **lineáris stack**: #1 base=#2 head, ... #18 base=019. Egyik sem main-re mutat. A `git merge-base --is-ancestor` szerint minden `feature/*` és `audit/*` ág őse a `feature/momap-firecrawl-tiles-020` ágnak (4db3664). Tehát a 020 az előzmények szuperhalmaza; a „legújabb = legjobb" itt tartalmilag igaz, de **működőképességét tesztek cáfolják** (lásd lent).
- `base` és `copilot/who-can-make-new-commits` = 95a62c1 (Initial commit), main őse → üres duplikátum ref.
- Cherry-pick/squash eltérő SHA-s duplikátum: nem azonosítható; a lánc fast-forward jellegű, a diffek ősi viszonyból következnek (INFERRED). Részletek: BRANCH-INVENTORY.json.
- A 020 ág nem tartalmazza a main 3 dokumentációs commitját (main 3 előrébb, 020 189 commit előrébb a közös őshöz képest).

## 2. Leltár (a 020 fa alapján, 232 követett fájl)
- Frontend (Angular 17): útvonalak `''`, `explore`, `g/:slug`, `access/:vertical[/guides/new|:id]`, `adatvedelem`, `sutik`, `impresszum`; 74 fájl.
- Backend (NestJS 10): modulok access, admin, auth, county, event, guides, ingestion, poi, settlement. API: /api/events, /api/pois, /api/counties, /api/ingestion, /api/admin, /api/guides, /api/partner/{catalog,guides}, /api/access[/admin/guides].
- DB: 4 SQL migráció (001 init, 002 events+ingestion, 003 settlements, 004 POI/event import mezők), PostGIS; `proposals/` mappa. Seed: scripts/*.sh|sql, apps/backend/scripts/seed.ts.
- Scraper/ingestion: adapters/, source-policy, ticket-source-registry, event-fingerprint (dedup), data-retention (snapshot/lejárat), ingestion.scheduler (3 cron: 02:00 napi, 03:00 vasárnap, 04:00 napi UTC).
- CI: **nincs** (.github hiányzik). Lockfile: gyökér package-lock.json (workspaces). Licenc: LICENSE fájl nincs; docs/research/02-license-and-compliance.md + polygon-clipping notice.
- Duplikált/árva/generált (nem töröltem): gyökér összefoglalók (OUTPUT.md, IMPLEMENTATION_*.md, INGESTION_FILES_SUMMARY.txt, To-do.md) és docs/outputs (27 fájl) – dokumentációs duplikációs jelöltek. `apps/backend/dist` NEM követett (npm build kimenet, csak lokálisan).
- Repo szabály: AGENTS.md (a 020 ágon) – commit/push/merge külön jóváhagyás; ellentmond a dev-doc „kis commitok" szabályának csak részben → ütközés esetén megállás.

## 3. Állítások vs. kód
| Állítás | Státusz | Bizonyíték |
|---|---|---|
| Backend build működik | **FAIL** | `nest build` exit 1: TS2307 `csv-parse/sync` – a csomag sehol nincs deklarálva |
| Lockfile szinkronban | **FAIL** | `npm ci` exit 1: `qrcode`, `@types/qrcode` hiányzik a lockfile-ból |
| Frontend production build | PASS | `ng build --configuration production` exit 0 (qrcode CommonJS figyelmeztetés) |
| Frontend „test" script | nem teszt | `test` = `ng build`; a valódi teszt `apps/frontend/tests/discovery.test.cjs` kézzel futtatva: 38/38 PASS |
| Backend unit (jest) | PASS | 6 suite, 30 teszt PASS |
| Backend node:test (.cjs) | PARTIAL | 11 fájl exit 0, `event-import-fields` FAIL (csv-parse hiány), `event-viewport.live` SKIP (DB hiány) |
| Lint backend | FAIL | nincs ESLint konfig; `eslint src` nem talál fájlt; a script ráadásul `--fix` (módosít) |
| Lint frontend | FAIL | `ng lint` nincs target (nincs @angular-eslint) |
| DB migrációk, seed, health, viewport | BLOCKED | Docker image futtatás nem engedélyezett |
| Térkép, megye/dátum/kategória szűrés (UI), mobil | UNVERIFIED | nincs böngészős futtatás; csak in-memory frontend logikai teszt (PARTIAL) |
| Admin/jogosulatlan elutasítás | PARTIAL | statikus/kódszintű tesztek PASS (access, foundation-security, mvp-moderation); HTTP szinten nem futott |
| Scraper fixture import, dedup, lejárat, snapshot | PARTIAL | jest: fingerprint, ticket-jsonld, source registry PASS; import útvonal (csv) FAIL; snapshot/retention nincs futtatott teszt (UNVERIFIED) |

## 4. Regressziók / nem tesztelt
Nincs új regresszió (nem módosítottam kódot). Nem tesztelt: lásd UNVERIFIED/BLOCKED sorok. Rollback: nincs változtatás a repón; a detached worktree (/tmp/stab-baseline) eldobható.
Következő lépés: BASELINE-REPORT.md és CONSOLIDATION-REPORT.md.
