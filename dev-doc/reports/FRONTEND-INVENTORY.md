# FRONTEND-INVENTORY — Momap 2.0 kiindulási Angular frontend

Dátum: 2026-12-21 | Forrás: phase/00-stabilization (frontend változatlan 4db3664-hez képest) | Angular 17, standalone + lazy route-ok

## Route-ok (apps/frontend/src/app/app.routes.ts)
| Útvonal | Komponens | Backend-függés |
|---|---|---|
| `''` | features/landing/landing.component | – (landing-content.ts statikus) |
| `explore` | features/explore/explore.component | /api/counties, /api/pois/viewport, /api/events/viewport |
| `g/:slug` | features/guest-guide/guest-guide.component | GET /api/guides/public/:slug, /api/guides/public/:slug/places (fetch) |
| `access/:vertical` | features/access/access.component | /api/access/* (session.request) |
| `access/:vertical/guides/new`, `…/guides/:id` | features/access/guide-editor.component | /api/access/organizations, /api/partner/guides[/:id], /api/partner/catalog |
| `adatvedelem`, `sutik`, `impresszum` | features/legal/legal-page.component | – |
| `**` | redirect `''` | – |

## Komponensek
Oldalak: landing, county-art, explore, guest-guide, access, guide-editor, legal-page, event-list. Megosztott: ad-slot, attribution-dialog, guide-qr (qrcode, CommonJS figyelmeztetés), category-icon, consent-banner. Gyökér: app.component és app-with-events.component (mindkettő `app-root` selector → duplikáció/árva jelölt, ellenőrizendő).

## Szolgáltatások és modellek (core/)
- `discovery.model.ts`: DiscoveryKind, MapMode (overview/transition/roam), DiscoveryLocation, MapPlace, SearchBounds.
- `county.service.ts`: CountySummary (id, name, nameEn, code, active, geometry, displayGeometry…), countySlug().
- `event.service.ts`: Event (id, title, category, startTime, endTime, venue, location GeoJSON Point, countyId, settlement, status, sponsored…).
- `poi.service.ts`: Poi (id, name, category, location, countyId, source, sourceId, sponsored, attribution…).
- `map.service.ts` (MapLibre, ViewportBounds), `map-pins.ts`, `country-mask.ts`; `privacy/consent.service.ts`; `features/access/access-session.service.ts` (SessionIdentity, role).
- Konfig: map-style.ts (külső stílus: tiles.openfreemap.org/styles/liberty – best-effort, nincs SLA), ads.config, site.config, category-visuals.

## API-szerződések, amelyeket az új backendnek ki kell szolgálnia
| Hívás | Forrás |
|---|---|
| GET /api/counties; GET /api/counties/:id; GET /api/counties/:id/geometry | county.service |
| GET /api/pois/viewport?(minLat,minLng,maxLat,maxLng,countyId…); GET /api/pois/:id | poi.service |
| GET /api/events (params); GET /api/events/viewport; GET /api/events/upcoming/:countyId; GET /api/events/:id; POST /api/events; PATCH /api/events/:id; PATCH /api/events/:id/cancel | event.service |
| GET /api/guides/public/:slug, …/places | guest-guide |
| /api/access/* (auth, szervezetek, admin moderáció), /api/partner/guides, /api/partner/catalog | access, guide-editor |
Megjegyzés: a viewport paraméternevek (a legacy backend `minLat/minLon/maxLat/maxLon` nevet használ a tesztje szerint) és az esemény/POI mezőnevek pontos egyeztetése a Master Plan feladata; a frontend dev proxy: `/api` → `http://localhost:3000`.

## Tesztek és smoke
- `ng build --configuration production` PASS (korábbi futás; a frontend forrás nem változott, újrafuttatás nem szükséges).
- `tests/discovery.test.cjs` 38/38 PASS (in-memory, nem böngészős).
- Böngészős fixture smoke (2026-12-21, saját mock szerver, nem a legacy backend): `/` betölt (cím: „Momap — Felfedezés és digitális vendégtérképek”); `/explore` betölt, hívja `GET /api/counties`-t, megjelenik a fejléc, keresőmező, megyelista gomb, süti-banner; a térkép stílusa a sandboxban nem elérhető (ERR_NAME_NOT_RESOLVED), az app ezt kezelten jelzi („A térkép betöltési hibát jelzett…”) és a lista használható marad. Mobil (390×844): a süti-banner eltakarja a „Vármegyék listája” gombot (kattintás elfogta a banner linkje) → P3 UX megfigyelés. Banner elutasítása/elfogadása nem volt engedélyezett, így a lista megnyitása, megyeválasztás és szűrők **UNVERIFIED**. Ez fixture smoke, nem backend-integrációs teszt.
