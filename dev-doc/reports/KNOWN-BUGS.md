# KNOWN-BUGS

Dátum: 2026-12-21 | Forrás SHA: 4db3664 | Minden státusz: OPEN

## BUG-001 — P0 — Backend nem építhető: hiányzó `csv-parse`
- Reprodukció: `npm ci` (lockfile javítás után) majd `npm run build -w apps/backend`
- Várt: sikeres build. Tényleges: exit 1, `TS2307: Cannot find module 'csv-parse/sync'` (apps/backend/src/modules/event/event-import.service.ts:3).
- Bizonyíték: /tmp/res/be-build.log; a csomag egyetlen package.json-ban és a lockfile-ban sincs.
- Javítás: `csv-parse@^5` felvétele az apps/backend-hez (tulajdonosi engedély szükséges; gh-advisory ellenőrzés).

## BUG-002 — P0 — `npm ci` meghiúsul: a lockfile nincs szinkronban
- Reprodukció: `npm ci` a gyökérben. Várt: telepítés. Tényleges: EUSAGE, hiányzik qrcode@1.5.4, @types/qrcode@1.5.6 és tranzitívok.
- Javítás: `npm install --package-lock-only` (patch: patches/lockfile-sync.patch). Reprodukálható CI/deploy előfeltétel.

## BUG-003 — P1 — `event-import-fields.test.cjs` FAIL
- Ok: BUG-001. Reprodukció: `node --test apps/backend/tests/event-import-fields.test.cjs`. Javítás: BUG-001.

## BUG-004 — P1 — Nincs CI, nincs hordozható teszt-parancs
- Frontend `npm test` = production build (nem teszt); a backend `npm test` csak jest-et fut, a 13 `.cjs` tesztet nem. Javítás: valódi `test` scriptek + GitHub Actions workflow.

## BUG-005 — P2 — Lint nem működik, backend lint `--fix`-szel módosít
- Backend: nincs ESLint konfig (`No files matching the pattern "src"`); frontend: `ng lint` nincs target. Javítás: konfig felvétele, `--fix` eltávolítása a script-ből.

## BUG-006 — P2 — DB/HTTP integrációs teszt nincs futtatva
- `event-viewport.live.test.cjs` SKIP (MOMAP_READONLY_TEST≠1). Migráció/seed/health: BLOCKED (Docker image nem engedélyezett). Státusz: UNVERIFIED.

## BUG-007 — P3 — ts-jest TS151002 figyelmeztetés; qrcode CommonJS bailout figyelmeztetés; LICENSE fájl hiányzik
