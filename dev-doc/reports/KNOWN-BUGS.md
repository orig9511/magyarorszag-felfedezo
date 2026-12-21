# KNOWN-BUGS

Dátum: 2026-12-21 (3. kör) | Forrás SHA: 4db3664 | Phase ág: f7c7d5b

## 3. kör — státuszok (tulajdonosi stratégiai döntés)
- BUG-008, BUG-009: **LEGACY / SUPERSEDED_BY_REBUILD** — nem javítottak, nem alkalmazandók (a patches/migrations-002-003-fix.patch csak történeti referencia). BUG-004, 005, 006, 010: legacy backend, nem kezelendő; BUG-006 az új rendszerben újraértelmezendő.
- BUG-012 (új, P3, OPEN, frontend): mobilon (390×844) a süti-banner eltakarja az /explore „Vármegyék listája” gombját (Playwright kattintás elfogva). Reprodukció: /explore, 390×844, banner nyitva.

(2. körös állapot:)

Státuszok: BUG-001/002/003 = FIXED_IN_PR (phase/00-stabilization), a többi OPEN.

## BUG-008 — P0 — SQL séma ≠ TypeORM entitások (snake_case vs camelCase) — OPEN
- Reprodukció: friss PostGIS + 001–004 migráció, majd `MOMAP_READONLY_TEST=1 DATABASE_URL=… node --test apps/backend/tests/event-viewport.live.test.cjs`.
- Várt: a viewport végpont a migrált sémán fut. Tényleges: az `events` táblán `start_time`, `county_id`, … van; az entitás/nyers SQL (`"startTime"`, `"ownerId"`, `"countyId"`, `"isTestData"`, `"moderationStatus"`) camelCase-t vár → "column does not exist". Ugyanez a `scripts/seed-dev-pois.sql`-re (exit 3). A guides/access tábláknak (`proposals/003,004,007`) csak javaslat-SQL-je van, a docker-compose nem alkalmazza.
- Bizonyíték: live teszt exit 1; `information_schema.columns` lista; app.module.ts nem állít naming strategyt, `synchronize:false`.
- Javaslat (tervezési döntés kell, nem minimális): új, ellenőrzött migráció a camelCase oszlopokhoz VAGY SnakeNamingStrategy + a nyers SQL-ek átírása; a proposals/ migrációk beemelése. Ezért nem javítottam.

## BUG-009 — P0 — 002 és 003 migráció friss adatbázison hibás — OPEN (javítás patch-ben)
- 002: `CREATE TRIGGER IF NOT EXISTS` nem létezik PostgreSQL-ben (syntax error). 003: települések seedje NOT NULL `county_id` hibával elhasal, ha a megyék nincsenek seedelve.
- Javítás kész, DB-n tesztelve (4/4 migráció PASS): patches/migrations-002-003-fix.patch. Nem commitoltam (migrációváltozás nem volt engedélyezve) – alkalmazás: `git apply`.

## BUG-010 — P2 — 104 npm audit sebezhetőség (6 critical, 33 high) — OPEN
- `npm audit` a phase ágon. Nem csv-parse. Javasolt külön, tesztelt függőségfrissítési fázis.

## BUG-011 — P2 — Távoli archive tag / `git merge origin/main` nem volt végrehajtható a környezetben — dokumentált blokk
- A mentés bundle-ben van (/root/momap-backup, külső hely, de ugyanazon a gépen; a tulajdonos másolja át tartós helyre).

## BUG-001 — P0 — Backend nem építhető: hiányzó `csv-parse` — FIXED_IN_PR (csv-parse ^7.0.3; ^5 sebezhető: GHSA-8cw4-87c7-c6xx)
- Reprodukció: `npm ci` (lockfile javítás után) majd `npm run build -w apps/backend`
- Várt: sikeres build. Tényleges: exit 1, `TS2307: Cannot find module 'csv-parse/sync'` (apps/backend/src/modules/event/event-import.service.ts:3).
- Bizonyíték: /tmp/res/be-build.log; a csomag egyetlen package.json-ban és a lockfile-ban sincs.
- Javítás: `csv-parse@^7.0.3` felvétele (commit f7c7d5b). Az eredetileg javasolt ^5 sebezhető (GHSA-8cw4-87c7-c6xx).

## BUG-002 — P0 — `npm ci` meghiúsul: a lockfile nincs szinkronban (FIXED_IN_PR, f7c7d5b; a patches/lockfile-sync.patch elavult)
- Reprodukció: `npm ci` a gyökérben. Várt: telepítés. Tényleges: EUSAGE, hiányzik qrcode@1.5.4, @types/qrcode@1.5.6 és tranzitívok.
- Javítás: `npm install --package-lock-only` (patch: patches/lockfile-sync.patch). Reprodukálható CI/deploy előfeltétel.

## BUG-003 — P1 — `event-import-fields.test.cjs` FAIL
- Ok: BUG-001. Reprodukció: `node --test apps/backend/tests/event-import-fields.test.cjs`. Javítás: BUG-001.

## BUG-004 — P1 — Nincs CI, nincs hordozható teszt-parancs
- Frontend `npm test` = production build (nem teszt); a backend `npm test` csak jest-et fut, a 13 `.cjs` tesztet nem. Javítás: valódi `test` scriptek + GitHub Actions workflow.

## BUG-005 — P2 — Lint nem működik, backend lint `--fix`-szel módosít
- Backend: nincs ESLint konfig (`No files matching the pattern "src"`); frontend: `ng lint` nincs target. Javítás: konfig felvétele, `--fix` eltávolítása a script-ből.

## BUG-006 — P2 — DB/HTTP integrációs teszt nem fut (2. kör: Docker DB elérhető, a teszt BUG-008 miatt FAIL; böngészős teszt BLOCKED)
- `event-viewport.live.test.cjs` SKIP (MOMAP_READONLY_TEST≠1). Migráció/seed/health: BLOCKED (Docker image nem engedélyezett). Státusz: UNVERIFIED.

## BUG-007 — P3 — ts-jest TS151002 figyelmeztetés; qrcode CommonJS bailout figyelmeztetés; LICENSE fájl hiányzik
