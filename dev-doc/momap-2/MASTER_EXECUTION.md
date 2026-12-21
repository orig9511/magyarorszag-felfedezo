# MOMAP 2.0 — Master execution contract
**Verzió:** 1.0; **dátum:** 2026-12-21; **tulajdonosi cél:** Phase 01–07 autonóm, szigorú végrehajtása, Phase 07 után teljes ellenőrzés.
## 1. Stratégiai hatókör
Az átvett Angular frontend (Phase 00 baseline: Angular 17; a Phase 01 izolált frontend jelenlegi toolchainje: Angular 22) megőrzése és ellenőrzött átszervezése; új ASP.NET Core 10 LTS moduláris monolit backend; EF Core/Npgsql/NetTopologySuite; Supabase PostgreSQL/PostGIS *fejlesztői* adatbázis; önálló Data Engine; forrásregiszter; minőségkapuk; admin; Cloudflare Pages/R2 felé hordozható infrastruktúra. A NestJS/TypeORM réteg történeti REFERENCIA, nem javítási cél. Régi BUG-008/009: LEGACY/SUPERSEDED, nem FIXED.
## 2. Határ és elv
- Pilot: Budapest és Debrecen (amennyiben adatjogok és minőség megengedik); a 20 magyar közigazgatási megye/főváros geometriai adatai teljesen külön kezelendők.
- MVP: publikus térkép, vármegye/település, POI, esemény-előfordulások, kereső/szűrő, vendégtérképek alapja, működő admin és ellenőrzött adatpipeline; prémium white-label, fizetés, ajánlórendszer V2 backlog.
- Tilos: production telepítés, domain vagy fizetős szolgáltatás vásárlása, valós felhasználók adatainak tömeges gyűjtése, nem engedélyezett scraping, auth/RBAC kerülő, titkok commitja, main force push, régi branch törlése külső mentés nélkül, teszt kikapcsolása „zöld” eredményért.
- Dokumentációs kontraktus, OpenAPI és élő kód ellentmondása BLOCKED, feloldás ADR-rel és célzott teszttel.
- Az AI nem feltételezhet hozzáférést Supabase/Cloudflare fiókokhoz. Külső side effect, adatbázis írás csak fejlesztői/sandbox környezeten, előre dokumentált migrációval, preflighttal és rollback tervvel.
## 3. Fázisorkesztráció
`main` = csak elfogadott állapot; egyetlen aktív `phase/XX-...` branch; minden fázis az előző fázis integrált main HEAD-jéből indul. 01 foundation → 02 database → 03 core API/frontend → 04 Data Engine → 05 quality/pub → 06 admin → 07 infra. Egy feladatra ne hozz létre további feature brancheket. Kis commitok, pull request, ténylegesen futtatott tesztek és kötelező jelentések.
Autonóm mód: ha az adott agent rendelkezik az ehhez szükséges *valós* jogokkal és az alább felsorolt összes gate zöld, jóváhagyható az adott phase PR merge és következő ág indítása a tulajdonos e dokumentummal adott keretfelhatalmazása alapján. Ha a repository szabály/ágvédelem külön jóváhagyást követel, azt tartsd be; ne kerüld meg. Egyetlen kötelező FAIL, BLOCKED, nyitott P0/P1 regresszió, biztonsági vagy migrációs eltérés esetén STOP, csak a fázison belül javíts. Dokumentációs vagy szépítési feladat ne bújjon fejlesztési gate mögé.
## 4. Fáziskapu (az összes fázisban)
1. PRE: tiszta worktree; kiinduló SHA; AGENTS.md, manifest, függőségek, környezet; dokumentált scope.
2. CONTRACT: API/DB séma kompatibilitás; ADR ha döntés változik; nincs nem tervezett modul.
3. BUILD: érintett alkalmazások valós buildje; frontend `ng build`, backend `dotnet build`; új warning áttekintése.
4. TEST: kötelező automatizált tesztek, integrációs fixture PostGIS; `dotnet test`; frontend logikai + Playwright smoke; a skipped nem PASS.
5. QUALITY: statikus lint/format (amikor bevezetve), dependency/security scan, auth kontrollok, titokkeresés, migráció dry-run és rollback, adatforrás licences gate.
6. REPORT: `dev-doc/reports/phase-XX/{PHASE-REPORT.md,KNOWN-BUGS.md,TEST-RESULTS.json,EXECUTION-STATE.json,CHANGELOG.md,DECISIONS.md}`; PDF két riportból ha eszköz támogatja, különben BLOCKED a PDF mező, ne állítsd hogy készült.
7. PR: változáslista, tesztek pontos parancsa/exit, képernyőkép ahol releváns, kockázat, rollback, CI eredmény.
8. PASS csak igazoltan teljesített kötelező fáziskritériumokkal; egyébként PARTIAL/FAIL/BLOCKED. Következő phase nem indulhat BLOCKED/FAIL mellett.
## 5. Külön jóváhagyást igénylő műveletek
Bármilyen fizetős aktiválás, éles DNS/config módosítás, külső forrás hálózati scrapingja, valódi adatok törlése/migrálása, publikus deploy, production credential hozzáférés, architekturális szétbontás microservice-ekre, admin/MFA kikapcsolás, nagy költségű AI/API használat. A Phase 07 csak readiness és izolált staging-gyakorlat, nem prod deployment.
## 6. A terv dokumentáltan változó részei
Supabase konkrét project ID/host, Cloudflare account/domain, adapterek jogi engedélye, map tile provider SLA, provider API limitek, választott hosting: `UNSET` a kapcsolódó ADR-ekig. A felhasználó fiókja létezik, ez nem jelent programozott hozzáférést. Azonos fázisban inkább helyi PostGIS + dummy S3 adapter, mint titkokra várakozás.
## 7. Főbb kockázatok
- 104 korábbi npm audit finding: csak az átvett frontend éles és fejlesztői függőségein célzott vizsgálat, nem a NestJS réteg tömeges frissítése.
- BUG-012 mobil süti banner; viewport minLng vs minLon; MapLibre external style fallback; megyeszűrés nem igazolt; auth és partner frontend részben csak mockolva.
- Adatforrás engedély/jog, duplikált események, hibás geokódolás, elfogyó ingyenes DB, adatok és árak, hard delete.
## 8. Phase 07 végső handoff
Architektúra/ADR, schema dump, OpenAPI, test artifact, coverage, old/new route mátrix, security review, adatforrás-licenc mátrix, migráció/restore gyakorlat, performance/soak bizonyíték, Cloudflare/VPS TCO becslés, P0–P3 lista, részletes telepítési runbook; STOP tulajdonosi teljes felülvizsgálatra.
