# BASELINE-REPORT

## 3. kör (2026-12-21) — tulajdonosi döntés
A baseline elfogadott legacy baseline (PR #19), működési státusz: PARTIAL; audit: CLOSED_WITH_ACCEPTED_LEGACY_LIMITATIONS. Backend javítás, migrációs javítások, tömeges dependency-frissítés és lint-bevezetés nem történik. A korábbi sikeres eredmények (build, jest 30, 12 .cjs fájl, frontend 38) érvényesek, mert a forráskód azóta nem változott (csak dev-doc/reports). Új: frontend fixture smoke (FRONTEND-INVENTORY.md) – nem backend-integrációs teszt. A /explore betöltődik, a térkép külső stílusa sandboxban elérhetetlen, kezelt hibaüzenettel.

Dátum: 2026-12-21 | Forrás SHA: 4db36647e5accaf66de38805b167b879bb582db5 | Cél: `phase/00-stabilization`, kódszintű utolsó commit f7c7d5b (a branch csúcsa a PR-ben) | Környezet: Node v26.13.1, npm 11.20.0, Linux

## 2. kör (tulajdonosi engedély után) — ÖSSZEFOGLALÓ: **PARTIAL**
A reprodukálható build helyreállt (npm ci, backend + frontend build, tsc, jest, minden .cjs teszt PASS). Az adatbázis-ellenőrzés viszont **új P0 hibát tárt fel**: a SQL migrációk snake_case oszlopokat hoznak létre, a TypeORM entitások és a nyers SQL-ek camelCase oszlopokat várnak (`"startTime"`, `"countyId"`, `"ownerId"`…). A viewport/POI/esemény végpontok migrált DB-n nem működhetnek (KNOWN-BUGS BUG-008). Böngészős teszt emiatt nem értelmes → BLOCKED.

| Parancs | Exit | Eredmény |
|---|---|---|
| `git switch -c phase/00-stabilization` (4db3664-ről, detached worktree /tmp/stab-baseline) | 0 | ág létrejött, pusholva |
| `git checkout origin/main -- dev-doc` | 0 | valódi dev-doc (f2f1c8f) átemelve; `git merge origin/main` elutasítva (nem kerültem meg) |
| `npm install csv-parse@^7.0.3 -w apps/backend` | 0 | deklarálva. **^5 NEM**: GHSA-8cw4-87c7-c6xx (`columns` opció, <7.0.2), az event-import pont ezt használja |
| `npm ci` | 0 | PASS |
| `npm run build -w apps/backend` | 0 | PASS |
| `npx tsc --noEmit` (backend) | 0 | PASS |
| `npx jest` (backend) | 0 | 6 suite / 30 teszt PASS |
| `node --test tests/*.test.cjs` (12 fájl) | 0×12 | 11 fájl PASS (event-import-fields most PASS), live viewport SKIP |
| `ng build --configuration production` | 0 | PASS |
| `node --test tests/discovery.test.cjs` (frontend) | 0 | 38/38 PASS |
| `npm audit` | — | 104 meglévő sebezhetőség (4 low / 61 moderate / 33 high / 6 critical); csv-parse már nem szerepel. Nem javítottam (hatókörön kívül, P2) |
| `docker run postgis/postgis:17-3.4` (izolált, 127.0.0.1:55433, saját konténer, a végén törölve) | 0 | PASS |
| 001–004 migráció friss DB-n | 001 ✔, **002 ✖**, **003 ✖**, 004 ✔ | 002: `CREATE TRIGGER IF NOT EXISTS` érvénytelen; 003: NOT NULL county_id seed hiba |
| 001–004 migráció a javított SQL-lel (patch: patches/migrations-002-003-fix.patch, **nem commitolva**, mert nem volt engedélyezve) | 0×4 | PASS |
| seed-counties (82 sor SQL) | 0 | PASS |
| `scripts/seed-dev-pois.sql` | 3 | FAIL: `"countyId"` oszlop nem létezik (BUG-008 következménye) |
| `event-viewport.live.test.cjs` (MOMAP_READONLY_TEST=1, izolált DB) | 1 | FAIL: `"startTime"` oszlop nincs (BUG-008) |
| `git bundle create --all` + `verify` + restore-teszt | 0 | /root/momap-backup/momap-all-20261221.bundle (8,5 MB, 29 ref; 25 remote ref visszaállítva külön klónban, 020 tip = 4db3664) |
| `git tag archive/phase00/...` + push | — | **DENIED** (távoli tag nem engedélyezett) |
| Böngészős/mobil teszt, admin HTTP, scraper import DB-vel, snapshot | — | BLOCKED/UNVERIFIED (BUG-008 miatt nincs működő backend DB) |
| Lint konfig vizsgálat | — | backend: nincs ESLint konfig és a script `--fix`-et használ; frontend: van `.eslintrc.json`, de `angular.json` nem tartalmaz lint targetet és nincs `@angular-eslint`. Bevezetés új dev függőségeket igényel → nem végeztem el (P2, javaslat a KNOWN-BUGS-ban) |

Ágak beépülése újraellenőrizve: mind a 21 `feature/*` és `audit/*` ág őse a phase ág csúcsának (`git merge-base --is-ancestor`, 0 hiányzó) → újramerge nem szükséges.

## 1. kör (eredeti, elavult állapot)

## Kiválasztás és indoklás
Jelölt: `feature/momap-firecrawl-tiles-020` (4db3664). Indok: minden más feature/audit ág őse (merge-base --is-ancestor), legteljesebb alkalmazás (backend+frontend+DB+ingestion), 18 PR stack csúcsa. **Feltételes**: a jelölt jelenleg nem építhető (P0 hibák). A baseline státusz: **FAIL (javítás blokkolva)**.
Izoláció: `git worktree add --detach /tmp/stab-baseline 4db3664` (a repó main checkoutját nem módosítja).

## Futtatott parancsok
| Parancs | Exit | Eredmény |
|---|---|---|
| `npm ci` (eredeti lockfile) | 1 | lockfile nincs szinkronban (qrcode) |
| `npm install --package-lock-only` | 0 | lockfile javítás, patch: patches/lockfile-sync.patch (nem commitolt) |
| `npm ci` (javított lockfile) | 0 | telepítve |
| `npm run build -w apps/backend` | 1 | TS2307 csv-parse/sync |
| `npx tsc --noEmit` (backend) | 2 | ugyanaz a hiba |
| `npx eslint src` (backend, --fix nélkül) | 2 | nincs konfig/fájl |
| `npx jest` (backend) | 0 | 6 suite / 30 teszt PASS |
| `node --test tests/*.test.cjs` (backend, 12 fájl) | 11×0, 1×1 | `event-import-fields` FAIL (csv-parse); `event-viewport.live` SKIP |
| `ng build --configuration production` | 0 | PASS |
| `ng lint` | 1 | nincs lint target |
| `node --test tests/discovery.test.cjs` (frontend) | 0 | 38/38 PASS |
| `npm install csv-parse -w apps/backend` | — | **DENIED** (új függőség nem engedélyezett) |
| `docker run postgis/postgis:17-3.4 ...` | — | **DENIED** (2 kísérlet különböző paraméterekkel; nem kerültem meg) |

## Bizonyíték-összefoglaló
PASS: frontend prod build, jest 30, frontend logikai teszt 38, 11 backend node teszt. FAIL: backend build/tsc, event-import teszt, lint (mindkettő), npm ci eredeti lockfile-lal. BLOCKED: DB migráció/seed/health/viewport. UNVERIFIED: böngészős térkép/mobil, HTTP szintű admin/auth.
A `jest` ts-jest figyelmeztetése (TS151002 isolatedModules) nem hiba.

## Minimális javítás javaslata (nem alkalmazva)
1. lockfile szinkron (patch kész, 360 sor diff, csak lock).
2. `csv-parse` (^5) felvétele az apps/backend függőségei közé + lock.
3. Lint konfig (nem baseline-kritikus, P2).
Nem tesztelt funkciók, regressziók, rollback: lásd AUDIT.md. Következő lépés: tulajdonosi döntés a csv-parse függőségről és a phase ág létrehozásáról.
