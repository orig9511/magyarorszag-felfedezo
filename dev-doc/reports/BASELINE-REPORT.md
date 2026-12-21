# BASELINE-REPORT

Dátum: 2026-12-21 | Forrás SHA: 4db36647e5accaf66de38805b167b879bb582db5 | Cél SHA: nincs (phase ág nem jött létre) | Környezet: Node v26.13.1, npm 11.20.0, Linux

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
